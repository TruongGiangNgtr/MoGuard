namespace Guardian.Api.RiskEngine;

// Max wait per Risk Engine endpoint: API Contract 1.2 and 5 (no retry).
public static class RiskEngineTimeouts
{
    public static readonly TimeSpan Score = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan ThresholdsSuggest = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan ChatAnalyze = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan VerifyQuestions = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan VerifyEvaluate = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan Evaluation = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan Health = TimeSpan.FromSeconds(2);
}
