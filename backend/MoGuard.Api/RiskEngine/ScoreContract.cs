namespace MoGuard.Api.RiskEngine;

// API Contract 5.1 (POST /internal/v1/score). Property names serialize as camelCase.
public record ScoreUser(int AgeYears, int AccountAgeDays);
public record ScoreSettings(long? ThresholdUnusual, long? ThresholdGuardian, string ThresholdSource, long? UsualAmountAnswer);
public record ScoreTransaction(string RecipientKey, string RecipientType, long Amount, string? Note, DateTimeOffset CreatedAt);
public record ScoreHistoryItem(string RecipientKey, long Amount, DateTimeOffset CompletedAt, bool MarkedScam);
public record ChatSignal(string Type, string Quote);
public record ScoreRequest(Guid RequestId, string Mode, ScoreUser User, ScoreSettings Settings,
    ScoreTransaction Transaction, List<ScoreHistoryItem> History, List<ChatSignal> ChatSignals);

public record ScoreSignal(string Code, string Detail);
public record ScoreResponse(string Decision, string Familiarity, long ComparedAmount, bool RedWarning,
    List<ScoreSignal> Signals, List<string> RulesApplied, List<string> Reasons, string EngineVersion);
