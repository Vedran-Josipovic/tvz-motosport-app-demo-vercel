using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MotorsportPlatform.Api.Infrastructure.Data;
using MotorsportPlatform.Api.Infrastructure.Email;
using MotorsportPlatform.Api.Modules.Auth.Domain;
using MotorsportPlatform.Api.Shared.Domain;

namespace MotorsportPlatform.Api.Modules.Auth.Application;

public record RegisterRequest(string Email, string Password, string DisplayName);
public record LoginRequest(string Email, string Password);
public record ForgotPasswordRequest(string Email);
public record ResetPasswordRequest(string Token, string NewPassword);
public record VerifyEmailRequest(string Token);
public record AuthResult(Guid UserId, string DisplayName, string[] Roles, string Token);

public class AuthService
{
    private readonly AppDbContext _db;
    private readonly IEmailService _email;
    private readonly IClock _clock;
    private readonly IConfiguration _config;
    private readonly ILogger<AuthService> _logger;

    public AuthService(AppDbContext db, IEmailService email, IClock clock, IConfiguration config, ILogger<AuthService> logger)
    {
        _db = db;
        _email = email;
        _clock = clock;
        _config = config;
        _logger = logger;
    }

    public async Task<(Guid UserId, string Email)> RegisterAsync(RegisterRequest req, CancellationToken ct)
    {
        var existing = await _db.Users.FirstOrDefaultAsync(u => u.Email == req.Email.ToLower(), ct);
        if (existing != null)
            throw new AppException("EMAIL_TAKEN", "Email is already registered", 409);

        var user = new User
        {
            Email = req.Email.ToLower(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password, 12),
            DisplayName = req.DisplayName,
            CreatedAt = _clock.UtcNow,
            UpdatedAt = _clock.UtcNow
        };

        _db.Users.Add(user);

        var participantRole = new UserRole
        {
            Role = Roles.Participant,
            GrantedAt = _clock.UtcNow
        };
        user.Roles.Add(participantRole);

        await _db.SaveChangesAsync(ct);

        var rawToken = GenerateSecureToken();
        var tokenHash = HashToken(rawToken);
        var verifyToken = new EmailVerificationToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = _clock.UtcNow.AddHours(24)
        };
        _db.EmailVerificationTokens.Add(verifyToken);
        await _db.SaveChangesAsync(ct);

        var baseUrl = _config["App:BaseUrl"] ?? "http://localhost:3000";
        var verifyUrl = $"{baseUrl}/auth/verify-email?token={Uri.EscapeDataString(rawToken)}";
        await _email.SendEmailVerificationAsync(user.Email, user.DisplayName, verifyUrl, ct);

        return (user.PublicId, user.Email);
    }

    public async Task VerifyEmailAsync(string rawToken, CancellationToken ct)
    {
        var hash = HashToken(rawToken);
        var token = await _db.EmailVerificationTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (token == null || token.UsedAt != null || token.ExpiresAt < _clock.UtcNow)
            throw new AppException("TOKEN_INVALID_OR_EXPIRED", "Verification token is invalid or expired", 400);

        token.UsedAt = _clock.UtcNow;
        token.User.EmailVerifiedAt = _clock.UtcNow;
        token.User.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest req, CancellationToken ct)
    {
        var user = await _db.Users
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Email == req.Email.ToLower(), ct);

        if (user == null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            throw new AppException("INVALID_CREDENTIALS", "Invalid email or password", 401);

        if (user.EmailVerifiedAt == null)
            throw new AppException("EMAIL_NOT_VERIFIED", "Please verify your email before logging in", 403);

        if (!user.IsActive)
            throw new AppException("ACCOUNT_INACTIVE", "Account is deactivated", 403);

        var roles = user.Roles.Select(r => r.Role).ToArray();
        var token = GenerateJwt(user, roles);
        return new AuthResult(user.PublicId, user.DisplayName, roles, token);
    }

    public async Task ForgotPasswordAsync(string email, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email.ToLower(), ct);
        if (user == null) return; // Anti-enumeration: always succeed

        var rawToken = GenerateSecureToken();
        var hash = HashToken(rawToken);
        var token = new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = hash,
            ExpiresAt = _clock.UtcNow.AddHours(24)
        };
        _db.PasswordResetTokens.Add(token);
        await _db.SaveChangesAsync(ct);

        var baseUrl = _config["App:BaseUrl"] ?? "http://localhost:3000";
        var resetUrl = $"{baseUrl}/auth/reset-password?token={Uri.EscapeDataString(rawToken)}";
        await _email.SendPasswordResetAsync(user.Email, user.DisplayName, resetUrl, ct);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest req, CancellationToken ct)
    {
        var hash = HashToken(req.Token);
        var token = await _db.PasswordResetTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (token == null || token.UsedAt != null || token.ExpiresAt < _clock.UtcNow)
            throw new AppException("TOKEN_INVALID_OR_EXPIRED", "Reset token is invalid or expired", 400);

        token.User.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword, 12);
        token.User.UpdatedAt = _clock.UtcNow;
        token.UsedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<User?> GetUserAsync(Guid publicId, CancellationToken ct)
    {
        return await _db.Users.Include(u => u.Roles).FirstOrDefaultAsync(u => u.PublicId == publicId, ct);
    }

    private string GenerateJwt(User user, string[] roles)
    {
        var key = GetSigningKey();
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.PublicId.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new("display_name", user.DisplayName),
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"] ?? "motorsport-platform",
            audience: _config["Jwt:Audience"] ?? "motorsport-platform",
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private SymmetricSecurityKey GetSigningKey()
    {
        var secret = _config["Jwt:Secret"] ?? "dev-secret-key-change-in-production-min-32-chars";
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }

    private static string GenerateSecureToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace("+", "-").Replace("/", "_").TrimEnd('=');
    }

    private static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes).ToLower();
    }
}
