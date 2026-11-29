using System.Security.Claims;
using System.Text;
using MoGuard.Api.Common.Errors;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MoGuard.Api.Common.Auth;

public static class AuthExtensions
{
    public const int JwtLifetimeHours = 24; // used when the login endpoint issues tokens

    public static Guid CurrentUserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue("sub"), out var id)
            ? id
            : throw new ApiException("UNAUTHORIZED", 401, "Thiếu hoặc sai thông tin đăng nhập.");

    public static string IssueToken(this IConfiguration config, Guid userId, DateTimeOffset now) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Claims = new Dictionary<string, object> { ["sub"] = userId.ToString() },
            NotBefore = now.UtcDateTime,
            Expires = now.UtcDateTime.AddHours(JwtLifetimeHours),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["JWT_SECRET"]!)), SecurityAlgorithms.HmacSha256),
        });

    public static IServiceCollection AddJwtAuth(this IServiceCollection services, IConfiguration config)
    {
        var secret = config["JWT_SECRET"];
        if (string.IsNullOrEmpty(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
            throw new InvalidOperationException("JWT_SECRET is missing or shorter than 32 bytes.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false; // keep "sub" as is
            o.TokenValidationParameters = new TokenValidationParameters
            {
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
            };
            o.Events = new JwtBearerEvents
            {
                OnChallenge = ctx =>
                {
                    ctx.HandleResponse();
                    return ApiError.WriteAsync(ctx.HttpContext, 401, "UNAUTHORIZED", "Thiếu hoặc sai thông tin đăng nhập.");
                },
                OnForbidden = ctx =>
                    ApiError.WriteAsync(ctx.HttpContext, 403, "FORBIDDEN", "Bạn không có quyền thực hiện thao tác này."),
            };
        });
        services.AddAuthorization();
        return services;
    }
}
