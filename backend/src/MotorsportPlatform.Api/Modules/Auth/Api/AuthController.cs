using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotorsportPlatform.Api.Modules.Auth.Application;

namespace MotorsportPlatform.Api.Modules.Auth.Api;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;

    public AuthController(AuthService auth) => _auth = auth;

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterDto dto, CancellationToken ct)
    {
        var (userId, email) = await _auth.RegisterAsync(new RegisterRequest(dto.Email, dto.Password, dto.DisplayName), ct);
        return StatusCode(201, new { userId, email, message = "Verification email sent" });
    }

    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailDto dto, CancellationToken ct)
    {
        await _auth.VerifyEmailAsync(dto.Token, ct);
        return Ok(new { message = "Email verified" });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginDto dto, CancellationToken ct)
    {
        var result = await _auth.LoginAsync(new LoginRequest(dto.Email, dto.Password), ct);

        // Cross-origin (Vercel frontend + Render backend) requires SameSite=None; Secure=true
        var env = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
        var isProd = env.IsProduction();
        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = isProd,
            SameSite = isProd ? SameSiteMode.None : SameSiteMode.Lax,
            MaxAge = TimeSpan.FromDays(7)
        };
        Response.Cookies.Append("__msport_session", result.Token, cookieOptions);

        return Ok(new { userId = result.UserId, displayName = result.DisplayName, roles = result.Roles });
    }

    [HttpPost("logout")]
    [Authorize]
    public IActionResult Logout()
    {
        Response.Cookies.Delete("__msport_session");
        return NoContent();
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto dto, CancellationToken ct)
    {
        await _auth.ForgotPasswordAsync(dto.Email, ct);
        return Ok(new { message = "If account exists, reset email sent" });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto, CancellationToken ct)
    {
        await _auth.ResetPasswordAsync(new ResetPasswordRequest(dto.Token, dto.NewPassword), ct);
        return Ok(new { message = "Password updated" });
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var publicId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value ?? throw new UnauthorizedAccessException());
        var user = await _auth.GetUserAsync(publicId, ct);
        if (user == null) return Unauthorized();
        return Ok(new
        {
            userId = user.PublicId,
            email = user.Email,
            displayName = user.DisplayName,
            phone = user.Phone,
            roles = user.Roles.Select(r => r.Role).ToArray()
        });
    }
}

public record RegisterDto(string Email, string Password, string DisplayName);
public record LoginDto(string Email, string Password);
public record ForgotPasswordDto(string Email);
public record ResetPasswordDto(string Token, string NewPassword);
public record VerifyEmailDto(string Token);
