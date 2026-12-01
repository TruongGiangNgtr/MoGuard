namespace MoGuard.Api.RiskEngine;

// Any exception from a call means "engine unavailable": callers apply the BR-28 fallback (/score)
// or BR-38 (/verify/analyze, verdict UNCERTAIN).
public interface IRiskEngineClient
{
    Task<ScoreResponse> ScoreAsync(ScoreRequest request, CancellationToken ct = default);

    Task<ThresholdsResponse> SuggestThresholdsAsync(ThresholdsRequest request, CancellationToken ct = default);

    Task<ChatAnalyzeResponse> AnalyzeChatAsync(ChatAnalyzeRequest request, CancellationToken ct = default);

    Task<VerifyPromptsResponse> VerifyPromptsAsync(VerifyPromptsRequest request, CancellationToken ct = default);

    Task<VerifyAnalyzeResponse> VerifyAnalyzeAsync(VerifyAnalyzeRequest request, CancellationToken ct = default);

    // API Contract 5.6: the engine result as it is, nulls included, for the Console. Never recomputed here.
    Task<System.Text.Json.JsonElement> EvaluationAsync(CancellationToken ct = default);
}
