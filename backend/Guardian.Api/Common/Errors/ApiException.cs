namespace Guardian.Api.Common.Errors;

public class ApiException(string code, int httpStatus, string message, object? details = null) : Exception(message)
{
    public string Code { get; } = code;
    public int HttpStatus { get; } = httpStatus;
    public object Details { get; } = details ?? new { };
}
