namespace MoGuard.Api.RiskEngine;

// API Contract 5.2 (POST /internal/v1/thresholds/suggest). Property names serialize as camelCase.
public record ThresholdsRequest(ScoreUser User, List<ScoreHistoryItem> History, long? UsualAmountAnswer);
public record ThresholdsResponse(long ThresholdUnusual, long ThresholdGuardian, string Source, int BasedOnTransactions, double PersonalWeight);
