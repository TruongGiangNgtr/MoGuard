using MoGuard.Api.Common.Errors;

namespace MoGuard.Api.Common.Persistence;

// 15 tables of docs/02-data-model-persona.md section 3. Plain rows: no navigation properties,
// relations are configured by foreign key in AppDbContext. jsonb columns hold raw JSON text.
// Status-like text columns are validated by CHECK constraints in AppDbContext, not by C# enums.

public abstract class Row
{
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public abstract class IdRow : Row
{
    public Guid Id { get; set; } = Guid.NewGuid();
}

public class User : IdRow
{
    public string Phone { get; set; } = "";
    public string FullName { get; set; } = "";
    public DateOnly DateOfBirth { get; set; }
    public string PinHash { get; set; } = "";
    public DateTimeOffset AccountOpenedAt { get; set; }
    public string? PersonaCode { get; set; }
    public bool IsSeed { get; set; }
}

public class BankDirectoryAccount : IdRow
{
    public string BankCode { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string HolderName { get; set; } = "";
    public string Category { get; set; } = "";
    public string? ScenarioTag { get; set; } // never returned to the web or the Risk Engine (Data Model principle 3)
}

public class ProtectionSetting : Row
{
    public Guid UserId { get; set; }
    public string SafeMode { get; set; } = "OFF";
    public int WaitMinutes { get; set; } = 60;
    public long? ThresholdUnusual { get; set; }
    public long? ThresholdGuardian { get; set; }
    public string ThresholdSource { get; set; } = "DEFAULT";
    public long? UsualAmountAnswer { get; set; }
    public bool InitialSetupDone { get; set; }
    public bool SafeModeSuggested { get; set; }
    public DateTimeOffset? ThresholdsRecalculatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public bool IsSeed { get; set; }

    // First setup: thresholds are free (BR-25). The caller has checked that an ACTIVE guardian exists (BR-17).
    public void Enable(long unusual, long guardian, int waitMinutes, long? usualAmountAnswer, string source, DateTimeOffset now)
    {
        if (SafeMode == "ON" || InitialSetupDone) throw InvalidState();
        SafeMode = "ON"; InitialSetupDone = true; WaitMinutes = waitMinutes; UsualAmountAnswer = usualAmountAnswer;
        ThresholdUnusual = unusual; ThresholdGuardian = guardian; ThresholdSource = source; UpdatedAt = now;
    }

    // Back on after PAUSED (the last guardian left) with the settings kept as they were.
    public void Resume(DateTimeOffset now)
    {
        if (SafeMode == "ON" || !InitialSetupDone) throw InvalidState();
        SafeMode = "ON"; UpdatedAt = now;
    }

    // BR-19, BR-20: a guardian-approved or timed-out request turns the safe mode off; it can be turned on again with the settings kept.
    public void Disable(DateTimeOffset now)
    {
        if (SafeMode != "ON") throw InvalidState();
        SafeMode = "OFF"; UpdatedAt = now;
    }

    // BR-19: a raise of thresholds or a shorter wait, once approved or timed out.
    public void Loosen(long? unusual, long? guardian, int? waitMinutes, DateTimeOffset now)
    {
        if (unusual is { } u) ThresholdUnusual = u;
        if (guardian is { } g) ThresholdGuardian = g;
        if (unusual is not null || guardian is not null) ThresholdSource = "USER";
        if (waitMinutes is { } w) WaitMinutes = w;
        UpdatedAt = now;
    }

    // BR-21: no guardian left, so the base layer applies until the user adds one.
    public void Pause(DateTimeOffset now)
    {
        if (SafeMode != "ON") return;
        SafeMode = "PAUSED"; UpdatedAt = now;
    }

    // Raising protection only (BR-22): lower thresholds, longer wait.
    public void Tighten(long? unusual, long? guardian, int? waitMinutes, DateTimeOffset now)
    {
        if (!InitialSetupDone) throw InvalidState();
        if (unusual is { } u) ThresholdUnusual = u;
        if (guardian is { } g) ThresholdGuardian = g;
        if (unusual is not null || guardian is not null) ThresholdSource = "USER";
        if (waitMinutes is { } w) WaitMinutes = w;
        UpdatedAt = now;
    }

    ApiException InvalidState() =>
        new("INVALID_STATE", 409, "Thao tác không hợp lệ với trạng thái hiện tại của chế độ an toàn.", new { currentStatus = SafeMode });
}

public class ThresholdHistory : IdRow
{
    public Guid UserId { get; set; }
    public long ThresholdUnusual { get; set; }
    public long ThresholdGuardian { get; set; }
    public string Source { get; set; } = "";
    public bool IsSeed { get; set; }
}

public class GuardianLink : IdRow
{
    public Guid ProtectedUserId { get; set; }
    public Guid GuardianUserId { get; set; }
    public string? RelationLabel { get; set; }
    public string Status { get; set; } = "INVITED";
    public DateTimeOffset? RespondedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public bool IsSeed { get; set; }

    // State machine (SRS 6.3). The services never assign Status directly.
    public static GuardianLink Invite(Guid protectedUserId, Guid guardianUserId, string? relationLabel) =>
        new() { ProtectedUserId = protectedUserId, GuardianUserId = guardianUserId, RelationLabel = relationLabel };

    public void Accept(DateTimeOffset now) => Move("INVITED", "ACTIVE", now, responded: true);
    public void Decline(DateTimeOffset now) => Move("INVITED", "DECLINED", now, responded: true);
    public void Revoke(DateTimeOffset now) => Move("INVITED", "REVOKED", now, responded: false);
    public void Leave(DateTimeOffset now) => Move("ACTIVE", "LEFT", now, responded: false);
    public void Remove(DateTimeOffset now) => Move("ACTIVE", "REMOVED", now, responded: false); // BR-20

    void Move(string from, string to, DateTimeOffset now, bool responded)
    {
        if (Status != from)
            throw new ApiException("INVALID_STATE", 409, "Thao tác không hợp lệ với trạng thái hiện tại của lời mời.", new { currentStatus = Status });
        Status = to;
        if (responded) RespondedAt = now;
        if (to != "ACTIVE") EndedAt = now;
    }
}

public class TransferSession : IdRow
{
    public Guid UserId { get; set; }
    public string Status { get; set; } = "OPEN";
    public DateTimeOffset? ClosedAt { get; set; }

    public void Close(DateTimeOffset now)
    {
        if (Status == "CLOSED") return;
        Status = "CLOSED";
        ClosedAt = now;
    }
}

public class Transaction : IdRow
{
    public Guid? SessionId { get; set; }
    public string Type { get; set; } = "";
    public Guid? SenderUserId { get; set; }
    public string RecipientType { get; set; } = "";
    public Guid? RecipientUserId { get; set; }
    public Guid? RecipientBankAccountId { get; set; }
    public string RecipientKey { get; set; } = "";
    public long Amount { get; set; }
    public string? Note { get; set; }
    public string Status { get; set; } = "DRAFT";
    public string? FinalDecision { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? CompletedVia { get; set; }
    public Guid? MarkedScamBy { get; set; }
    public DateTimeOffset? MarkedScamAt { get; set; }
    public bool AiHold { get; set; } // BR-39: only a guardian approval lets it through
    public string? AiHoldSource { get; set; } // VERDICT or CARRY_OVER
    public bool IsSeed { get; set; }

    static readonly string[] Final = ["COMPLETED", "CANCELLED", "EXPIRED"];

    public bool IsFinal => Final.Contains(Status);

    // Initial state by final decision (API Contract 3.6). AI_VERIFY and GUARDIAN_REQUIRED both go through the
    // story first (FR-VER-02); a hold carried over from an earlier SCAM_LIKELY goes straight to the guardians (BR-39).
    public static Transaction NewTransfer(Guid sessionId, Guid senderId, Recipients.Recipient to, long amount, string? note, string decision,
        bool carryOverHold = false) => new()
    {
        SessionId = sessionId, Type = "TRANSFER", SenderUserId = senderId, RecipientType = to.Type, RecipientUserId = to.UserId,
        RecipientBankAccountId = to.BankAccountId, RecipientKey = to.Key, Amount = amount, Note = note, FinalDecision = decision,
        AiHold = carryOverHold, AiHoldSource = carryOverHold ? "CARRY_OVER" : null,
        Status = decision switch
        {
            "ALLOW" => "AWAITING_PIN", "WARN" => "DRAFT",
            _ => carryOverHold ? "GUARDIAN_PENDING" : "VERIFYING",
        },
    };

    // The AI verdict is applied (SRS 5.1): WARN lets the user decide, GUARDIAN_REQUIRED goes to the guardians, with a hold if SCAM_LIKELY.
    public void ApplyVerification(string outcome, bool aiHold)
    {
        if (Status != "VERIFYING") throw InvalidState();
        FinalDecision = outcome;
        if (outcome == "WARN") { Status = "DRAFT"; return; }
        Status = "GUARDIAN_PENDING";
        AiHold = aiHold;
        AiHoldSource = aiHold ? "VERDICT" : null;
    }

    // "Vẫn chuyển" after a WARN (API Contract 3.6).
    public void Proceed()
    {
        if (Status != "DRAFT" || FinalDecision != "WARN") throw InvalidState();
        Status = "AWAITING_PIN";
    }

    public void Cancel()
    {
        if (IsFinal) throw InvalidState();
        Status = "CANCELLED";
    }

    public void EnsureConfirmable()
    {
        if (Status is not ("AWAITING_PIN" or "APPROVED")) throw InvalidState();
    }

    public void EnsureSelfConfirmable()
    {
        if (Status != "SELF_CONFIRM_AVAILABLE") throw InvalidState();
    }

    // Money moves: after PIN, after a guardian approval that is still valid (checked by the caller), or by self-confirm (BR-15).
    public void Complete(DateTimeOffset now, bool selfConfirm = false)
    {
        if (selfConfirm) EnsureSelfConfirmable(); else EnsureConfirmable();
        CompletedVia = selfConfirm ? "SELF_CONFIRM" : Status == "APPROVED" ? "GUARDIAN_APPROVAL" : "PIN";
        Status = "COMPLETED";
        CompletedAt = now;
    }

    // Guardian flow (SRS 6.1). The services never assign Status directly.
    public void Approve() => Move("GUARDIAN_PENDING", "APPROVED");
    public void WaitExpired() => Move("GUARDIAN_PENDING", "SELF_CONFIRM_AVAILABLE");
    public void Resend() => Move("SELF_CONFIRM_AVAILABLE", "GUARDIAN_PENDING");

    public void Expire()
    {
        if (IsFinal) throw InvalidState();
        Status = "EXPIRED";
    }

    void Move(string from, string to)
    {
        if (Status != from) throw InvalidState();
        Status = to;
    }

    ApiException InvalidState() =>
        new("INVALID_STATE", 409, "Thao tác không hợp lệ với trạng thái hiện tại của giao dịch.", new { currentStatus = Status });
}

public class Assessment : IdRow
{
    public Guid TransactionId { get; set; }
    public string Kind { get; set; } = "";
    public string Mode { get; set; } = "";
    public string Decision { get; set; } = "";
    public string? Familiarity { get; set; }
    public long ComparedAmount { get; set; }
    public long? ThresholdUnusual { get; set; }
    public long? ThresholdGuardian { get; set; }
    public string Signals { get; set; } = "[]";
    public string RulesApplied { get; set; } = "[]";
    public string Reasons { get; set; } = "[]";
    public bool HasRedWarning { get; set; }
    public int? EngineLatencyMs { get; set; }
}

public class ChatCheck : IdRow
{
    public Guid SessionId { get; set; }
    public Guid UserId { get; set; }
    public string InputType { get; set; } = "";
    public int? ImageCount { get; set; }
    public string Status { get; set; } = "PROCESSING";
    public string? ScamSignals { get; set; } // [{type, quote}] only; never the image or the full chat text (BR-34)
    public bool? HasScamSignals { get; set; }
    public string? Summary { get; set; } // AI summary, no chat text (BR-34)
    public DateTimeOffset? CompletedAt { get; set; }
}

// One per transaction that goes through AI verification (FR-VER-02). Never holds the story or images (BR-34).
public class Verification : IdRow
{
    public Guid TransactionId { get; set; }
    public Guid UserId { get; set; }
    public string StartDecision { get; set; } = ""; // AI_VERIFY or GUARDIAN_REQUIRED, before the story (SRS 5.1)
    public string? Purpose { get; set; }
    public string? InputType { get; set; } // TEXT, IMAGE, TEXT_IMAGE
    public int? ImageCount { get; set; }
    public int? StoryLength { get; set; }
    public string Status { get; set; } = "IN_PROGRESS";
    public string? Verdict { get; set; }
    public string? VerdictSource { get; set; }
    public string? ScenarioType { get; set; }
    public string? Signals { get; set; } // [{type, quote}]
    public string? GuardianSummary { get; set; }
    public string? MemoryFeatures { get; set; } // {purpose, relation, isRecurring, scenarioType}, saved to context_memories later (BR-40)
    public string? Outcome { get; set; }
    public bool AiHold { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

// Features the user told about a past transfer (BR-40). No names, phones or story text.
public class ContextMemory : IdRow
{
    public Guid UserId { get; set; }
    public string RecipientKey { get; set; } = "";
    public Guid? SourceTransactionId { get; set; } // null for seed rows
    public string Purpose { get; set; } = "";
    public string Relation { get; set; } = "";
    public bool IsRecurring { get; set; }
    public string ScenarioType { get; set; } = "NONE";
    public bool IsSeed { get; set; }
}

public class GuardianRequest : IdRow
{
    public Guid TransactionId { get; set; }
    public int Round { get; set; } = 1; // 1 = first send, 2+ = resend (BR-15)
    public Guid ProtectedUserId { get; set; }
    public string Status { get; set; } = "PENDING";
    public DateTimeOffset WaitUntil { get; set; }
    public DateTimeOffset RemindAt { get; set; }
    public bool Reminded { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public DateTimeOffset? ApprovalExpiresAt { get; set; }
    public DateTimeOffset? SelfConfirmDeadline { get; set; }
    public string? ChatSignalsSnapshot { get; set; }
    public string? AiSummarySnapshot { get; set; } // {summary, scenarioType, signals}, shown to guardians (FR-GRD-04)
    public bool AiHold { get; set; } // copied from the transaction, picks the hold variant of the notification

    public static readonly TimeSpan ApprovalValidity = TimeSpan.FromMinutes(15); // BR-13
    public static readonly TimeSpan SelfConfirmWindow = TimeSpan.FromHours(24); // BR-15

    // One send. The self-confirm deadline is fixed by the first send and copied by every resend (BR-15).
    public static GuardianRequest Open(Guid transactionId, int round, Guid protectedUserId, DateTimeOffset now, TimeSpan wait, DateTimeOffset? selfConfirmDeadline) => new()
    {
        TransactionId = transactionId, Round = round, ProtectedUserId = protectedUserId, WaitUntil = now + wait, RemindAt = now + wait / 2,
        SelfConfirmDeadline = selfConfirmDeadline ?? now + wait + SelfConfirmWindow,
    };

    public void Approve(Guid guardianUserId, DateTimeOffset now)
    {
        Decide("APPROVED", guardianUserId, now);
        ApprovalExpiresAt = now + ApprovalValidity;
    }

    public void Reject(Guid guardianUserId, DateTimeOffset now) => Decide("REJECTED", guardianUserId, now);
    public void Withdraw() => Move("WITHDRAWN");
    public void WaitExpire() => Move("WAIT_EXPIRED"); // the wait is over: the request is no longer valid (BR-15)

    void Decide(string to, Guid guardianUserId, DateTimeOffset now)
    {
        Move(to);
        DecidedBy = guardianUserId;
        DecidedAt = now;
    }

    void Move(string to)
    {
        if (Status != "PENDING")
            throw new ApiException("INVALID_STATE", 409, "Yêu cầu không còn ở trạng thái chờ.", new { currentStatus = Status });
        Status = to;
    }
}

public class GuardianRequestTarget : Row
{
    public Guid RequestId { get; set; }
    public Guid GuardianUserId { get; set; }
    public string DeliveryStatus { get; set; } = "SENT";
    public DateTimeOffset? SeenAt { get; set; }
}

public class ProtectionChangeRequest : IdRow
{
    public Guid UserId { get; set; }
    public string ChangeType { get; set; } = "";
    public string Payload { get; set; } = "{}";
    public string Status { get; set; } = "PENDING";
    public DateTimeOffset AutoApplyAt { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? AppliedVia { get; set; }

    // SRS 6.2. Only a PENDING request can move; a decided one reports REQUEST_ALREADY_DECIDED, a withdrawn one REQUEST_EXPIRED.
    public void Apply(string via, Guid? decidedBy, DateTimeOffset now) { Leave("APPLIED"); AppliedVia = via; DecidedBy = decidedBy; DecidedAt = now; }
    public void Reject(Guid decidedBy, DateTimeOffset now) { Leave("REJECTED"); DecidedBy = decidedBy; DecidedAt = now; }
    public void Withdraw() => Leave("WITHDRAWN");

    void Leave(string to)
    {
        EnsurePending();
        Status = to;
    }

    public void EnsurePending()
    {
        if (Status is "APPLIED" or "REJECTED")
            throw new ApiException("REQUEST_ALREADY_DECIDED", 409, "Yêu cầu này đã được xử lý.", new { currentStatus = Status });
        if (Status != "PENDING")
            throw new ApiException("REQUEST_EXPIRED", 409, "Yêu cầu này đã hết hạn.", new { currentStatus = Status });
    }
}

public class Notification : IdRow
{
    public Guid RecipientUserId { get; set; }
    public string TemplateCode { get; set; } = "";
    public string Payload { get; set; } = "{}";
    public string? Variant { get; set; } // e.g. AI_HOLD for N05, N06, N08
    public string? ActionType { get; set; }
    public Guid? ActionRefId { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}

public class AuditLog : IdRow
{
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public Guid? EntityId { get; set; }
    public string? Details { get; set; }
}
