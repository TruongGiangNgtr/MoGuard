using System.Net.Http.Json;

namespace Guardian.Api.RiskEngine;

// Per-endpoint methods are added once API Contract section 5 types are settled.
// Base URL and X-Internal-Key are set in Program.cs. No retry.
// Callers map TimeoutException / HttpRequestException to the BR-28 fallback.
public class HttpRiskEngineClient(HttpClient http) : IRiskEngineClient
{
    internal Task<T?> PostAsync<T>(string path, object body, TimeSpan timeout, CancellationToken ct = default) =>
        SendAsync<T>(t => http.PostAsJsonAsync(path, body, t), timeout, ct);

    internal Task<T?> GetAsync<T>(string path, TimeSpan timeout, CancellationToken ct = default) =>
        SendAsync<T>(t => http.GetAsync(path, t), timeout, ct);

    static async Task<T?> SendAsync<T>(Func<CancellationToken, Task<HttpResponseMessage>> send, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            using var res = await send(cts.Token);
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadFromJsonAsync<T>(cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Risk Engine did not answer within {timeout.TotalSeconds}s.");
        }
    }
}
