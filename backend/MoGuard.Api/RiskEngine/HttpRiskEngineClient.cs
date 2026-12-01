using System.Net.Http.Json;

namespace MoGuard.Api.RiskEngine;

// Base URL and X-Internal-Key are set in Program.cs. No retry.
// Callers map TimeoutException / HttpRequestException to the BR-28 fallback.
public class HttpRiskEngineClient(HttpClient http) : IRiskEngineClient
{
    public async Task<ScoreResponse> ScoreAsync(ScoreRequest request, CancellationToken ct = default) =>
        await PostAsync<ScoreResponse>("/internal/v1/score", request, RiskEngineTimeouts.Score, ct)
        ?? throw new InvalidOperationException("Risk Engine returned an empty body.");

    public async Task<ThresholdsResponse> SuggestThresholdsAsync(ThresholdsRequest request, CancellationToken ct = default) =>
        await PostAsync<ThresholdsResponse>("/internal/v1/thresholds/suggest", request, RiskEngineTimeouts.ThresholdsSuggest, ct)
        ?? throw new InvalidOperationException("Risk Engine returned an empty body.");

    public async Task<ChatAnalyzeResponse> AnalyzeChatAsync(ChatAnalyzeRequest request, CancellationToken ct = default) =>
        await PostAsync<ChatAnalyzeResponse>("/internal/v1/chat/analyze", request, RiskEngineTimeouts.ChatAnalyze, ct)
        ?? throw new InvalidOperationException("Risk Engine returned an empty body.");

    public async Task<VerifyPromptsResponse> VerifyPromptsAsync(VerifyPromptsRequest request, CancellationToken ct = default) =>
        await PostAsync<VerifyPromptsResponse>("/internal/v1/verify/prompts", request, RiskEngineTimeouts.VerifyPrompts, ct)
        ?? throw new InvalidOperationException("Risk Engine returned an empty body.");

    public async Task<VerifyAnalyzeResponse> VerifyAnalyzeAsync(VerifyAnalyzeRequest request, CancellationToken ct = default) =>
        await PostAsync<VerifyAnalyzeResponse>("/internal/v1/verify/analyze", request, RiskEngineTimeouts.VerifyAnalyze, ct)
        ?? throw new InvalidOperationException("Risk Engine returned an empty body.");

    public async Task<System.Text.Json.JsonElement> EvaluationAsync(CancellationToken ct = default) =>
        await GetAsync<System.Text.Json.JsonElement>("/internal/v1/evaluation", RiskEngineTimeouts.Evaluation, ct);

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
