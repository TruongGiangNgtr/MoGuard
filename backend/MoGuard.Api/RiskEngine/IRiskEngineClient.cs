namespace MoGuard.Api.RiskEngine;

// Other endpoints (chat, verification) are added in later phases.
// Any exception from a call means "engine unavailable": callers apply the BR-28 fallback.
public interface IRiskEngineClient
{
    Task<ScoreResponse> ScoreAsync(ScoreRequest request, CancellationToken ct = default);

    Task<ThresholdsResponse> SuggestThresholdsAsync(ThresholdsRequest request, CancellationToken ct = default);
}
