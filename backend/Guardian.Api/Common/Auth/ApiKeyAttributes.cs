using System.Security.Cryptography;
using System.Text;
using Guardian.Api.Common.Errors;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Guardian.Api.Common.Auth;

// Compares a request header with a secret held in configuration (env var).
public abstract class ApiKeyAttribute(string header, string configName, string code, int status, string message)
    : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext ctx)
    {
        var expected = ctx.HttpContext.RequestServices.GetRequiredService<IConfiguration>()[configName];
        var given = ctx.HttpContext.Request.Headers[header].ToString();
        if (string.IsNullOrEmpty(expected) || !CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(given)), SHA256.HashData(Encoding.UTF8.GetBytes(expected))))
            throw new ApiException(code, status, message);
    }
}

public sealed class RequireAdminKeyAttribute()
    : ApiKeyAttribute("X-Admin-Key", "ADMIN_KEY", "ADMIN_KEY_INVALID", 403, "Mã quản trị không đúng.");

// Docs define no error code for a bad internal key; FORBIDDEN is a placeholder.
public sealed class RequireInternalKeyAttribute()
    : ApiKeyAttribute("X-Internal-Key", "INTERNAL_KEY", "FORBIDDEN", 403, "Khóa nội bộ không đúng.");
