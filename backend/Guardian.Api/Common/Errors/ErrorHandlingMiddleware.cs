namespace Guardian.Api.Common.Errors;

public class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> log)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try { await next(ctx); }
        catch (Exception) when (ctx.Response.HasStarted) { throw; }
        catch (ApiException e)
        {
            await ApiError.WriteAsync(ctx, e.HttpStatus, e.Code, e.Message, e.Details);
        }
        catch (Exception e)
        {
            log.LogError(e, "Unhandled exception");
            await ApiError.WriteAsync(ctx, 500, "INTERNAL_ERROR", "Hệ thống đang gặp sự cố. Vui lòng thử lại sau.");
        }
    }
}
