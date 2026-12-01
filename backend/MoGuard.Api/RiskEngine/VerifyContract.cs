namespace MoGuard.Api.RiskEngine;

// API Contract 5.3 to 5.5 (POST /internal/v1/chat/analyze, /verify/prompts, /verify/analyze).
public record ChatImage(string MimeType, string Data);
public record ChatAnalyzeRequest(Guid RequestId, List<ChatImage>? Images, string? Text);
public record ChatAnalyzeResponse(bool HasScamSignals, List<ChatSignal> Signals, string Summary);

public record VerifyPromptsRequest(string Purpose);
public record StoryPrompt(string Id, string Text);
public record VerifyPromptsResponse(List<StoryPrompt> Prompts);

public record Story(string? Text, List<ChatImage> Images);
public record VerifyMemory(string RecipientKey, string Purpose, string Relation, bool IsRecurring, string ScenarioType);
public record VerifyScore(string Decision, string Familiarity, long ComparedAmount, bool RedWarning, List<ScoreSignal> Signals);
public record VerifyAnalyzeRequest(Guid RequestId, string Purpose, Story Story, ScoreUser User, ScoreSettings Settings,
    ScoreTransaction Transaction, List<ScoreHistoryItem> History, List<VerifyMemory> Memories, VerifyScore Score,
    List<ChatSignal> ChatSignals);

public record MemoryFeatures(string Purpose, string Relation, bool IsRecurring, string ScenarioType);
public record VerifyAnalyzeResponse(string Verdict, string ScenarioType, List<ChatSignal> Signals, string GuardianSummary,
    string Outcome, bool AiHold, bool RedWarning, List<string> Reasons, MemoryFeatures MemoryFeatures,
    List<string> RulesApplied, string EngineVersion);
