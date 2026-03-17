using System.Text;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MotorsportPlatform.Api.Infrastructure.Data;
using MotorsportPlatform.Api.Infrastructure.Email;
using MotorsportPlatform.Api.Modules.Auth.Application;
using MotorsportPlatform.Api.Modules.Entries.Application;
using MotorsportPlatform.Api.Modules.Events.Application;
using MotorsportPlatform.Api.Modules.Results.Application;
using MotorsportPlatform.Api.Shared.Domain;
using MotorsportPlatform.Api.Shared.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Support PORT env var (Render, Railway, Fly.io etc.)
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
    builder.WebHost.UseUrls($"http://+:{port}");

// Database
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=localhost;Port=5432;Database=motorsport;Username=motorsport;Password=motorsport";

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// Hangfire
builder.Services.AddHangfire(config =>
    config.UsePostgreSqlStorage(c => c.UseNpgsqlConnection(connectionString)));
builder.Services.AddHangfireServer();

// Auth JWT
var jwtSecret = builder.Configuration["Jwt:Secret"] ?? "dev-secret-key-change-in-production-min-32-chars";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "motorsport-platform",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "motorsport-platform",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };

        // Read JWT from cookie
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                if (ctx.Request.Cookies.TryGetValue("__msport_session", out var token))
                    ctx.Token = token;
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

// CORS for Next.js frontend (supports comma-separated origins for staging + prod)
var frontendUrls = (builder.Configuration["App:FrontendUrl"] ?? "http://localhost:3000")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(frontendUrls)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials());
});

// Cache
builder.Services.AddMemoryCache();

// Application Services
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<EventService>();
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddScoped<ResultsService>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<IEmailService, LoggingEmailService>();

builder.Services.AddControllers()
    .AddJsonOptions(opts =>
    {
        opts.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    });

var app = builder.Build();

// Global error handler
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async ctx =>
    {
        var feature = ctx.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
        var ex = feature?.Error;
        ctx.Response.ContentType = "application/json";

        if (ex is AppException appEx)
        {
            ctx.Response.StatusCode = appEx.StatusCode;
            await ctx.Response.WriteAsJsonAsync(new
            {
                code = appEx.Code,
                message = appEx.Message,
                fields = appEx.Fields
            });
        }
        else
        {
            ctx.Response.StatusCode = 500;
            var logger = ctx.RequestServices.GetRequiredService<ILogger<Program>>();
            logger.LogError(ex, "Unhandled exception");
            await ctx.Response.WriteAsJsonAsync(new
            {
                code = "INTERNAL_ERROR",
                message = "An unexpected error occurred",
                traceId = System.Diagnostics.Activity.Current?.Id ?? ctx.TraceIdentifier
            });
        }
    });
});

// Note: HTTPS termination handled by reverse proxy (Render, nginx etc.) - no redirect needed here
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.UseHangfireDashboard("/hangfire");
app.MapControllers();

// Run EF migrations on startup (creates schema if not exists, safe to call repeatedly)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

app.Run();
