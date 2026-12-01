namespace MoGuard.Api.RiskEngine;

// Max wait per Risk Engine endpoint: API Contract 1.2 (no retry).
public static class RiskEngineTimeouts
{
    public static readonly TimeSpan Score = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan ThresholdsSuggest = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan ChatAnalyze = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan VerifyPrompts = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan VerifyAnalyze = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan Evaluation = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan Health = TimeSpan.FromSeconds(2);
}
