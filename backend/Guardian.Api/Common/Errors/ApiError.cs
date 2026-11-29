using System.Text.Json;

namespace Guardian.Api.Common.Errors;

public static class ApiError
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Format: { "error": { "code", "message", "details" } } (API Contract 1.1)
    public static Task WriteAsync(HttpContext ctx, int status, string code, string message, object? details = null)
    {
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        return ctx.Response.WriteAsync(JsonSerializer.Serialize(
            new { error = new { code, message, details = details ?? new { } } }, Json));
    }
}
