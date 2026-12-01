using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MoGuard.Api.Common.Persistence;

// Schema follows docs/02-data-model-persona.md sections 1, 3 and 4.
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<BankDirectoryAccount> BankDirectoryAccounts => Set<BankDirectoryAccount>();
    public DbSet<ProtectionSetting> ProtectionSettings => Set<ProtectionSetting>();
    public DbSet<ThresholdHistory> ThresholdHistory => Set<ThresholdHistory>();
    public DbSet<GuardianLink> GuardianLinks => Set<GuardianLink>();
    public DbSet<TransferSession> TransferSessions => Set<TransferSession>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Assessment> Assessments => Set<Assessment>();
    public DbSet<ChatCheck> ChatChecks => Set<ChatCheck>();
    public DbSet<Verification> Verifications => Set<Verification>();
    public DbSet<ContextMemory> ContextMemories => Set<ContextMemory>();
    public DbSet<GuardianRequest> GuardianRequests => Set<GuardianRequest>();
    public DbSet<GuardianRequestTarget> GuardianRequestTargets => Set<GuardianRequestTarget>();
    public DbSet<ProtectionChangeRequest> ProtectionChangeRequests => Set<ProtectionChangeRequest>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Table names are snake_case plurals set explicitly; column names by UseSnakeCaseNamingConvention.
        b.Entity<User>(e =>
        {
            e.ToTable("users");
            e.Property(x => x.Phone).HasMaxLength(15);
            e.Property(x => x.FullName).HasMaxLength(100);
            e.Property(x => x.PinHash).HasMaxLength(255);
            e.Property(x => x.PersonaCode).HasMaxLength(20);
            e.HasIndex(x => x.Phone).IsUnique();
            e.HasIndex(x => x.PersonaCode).IsUnique();
        });

        b.Entity<BankDirectoryAccount>(e =>
        {
            e.ToTable("bank_directory_accounts");
            e.Property(x => x.BankCode).HasMaxLength(10);
            e.Property(x => x.AccountNumber).HasMaxLength(20);
            e.Property(x => x.HolderName).HasMaxLength(100);
            e.Property(x => x.ScenarioTag).HasMaxLength(30);
            e.HasIndex(x => new { x.BankCode, x.AccountNumber }).IsUnique();
            In(e, "category", "UTILITY", "LANDLORD", "SHOP", "SUPPLIER", "INDIVIDUAL");
        });

        b.Entity<ProtectionSetting>(e =>
        {
            e.ToTable("protection_settings");
            e.HasKey(x => x.UserId);
            e.HasOne<User>().WithOne().HasForeignKey<ProtectionSetting>(x => x.UserId);
            e.Property(x => x.WaitMinutes).HasDefaultValue(60);
            In(e, "safe_mode", "OFF", "ON", "PAUSED");
            In(e, "threshold_source", "DEFAULT", "AI", "USER");
            e.ToTable(t => t.HasCheckConstraint("ck_protection_settings_wait_minutes", "wait_minutes IN (30, 60, 120)"));
        });

        b.Entity<ThresholdHistory>(e =>
        {
            e.ToTable("threshold_history");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            In(e, "source", "DEFAULT", "SETUP_AI", "SETUP_USER", "MONTHLY_AI", "USER_DECREASE", "CHANGE_REQUEST");
        });

        b.Entity<GuardianLink>(e =>
        {
            e.ToTable("guardian_links");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ProtectedUserId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.GuardianUserId);
            e.Property(x => x.RelationLabel).HasMaxLength(30);
            In(e, "status", "INVITED", "ACTIVE", "DECLINED", "REVOKED", "LEFT", "REMOVED");
            e.ToTable(t => t.HasCheckConstraint("ck_guardian_links_not_self", "protected_user_id <> guardian_user_id")); // BR-18
            // One INVITED/ACTIVE row per pair. The cap of 3 per user (BR-17) is enforced in the service.
            e.HasIndex(x => new { x.ProtectedUserId, x.GuardianUserId }).IsUnique()
                .HasFilter("status IN ('INVITED', 'ACTIVE')");
        });

        b.Entity<TransferSession>(e =>
        {
            e.ToTable("transfer_sessions");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            In(e, "status", "OPEN", "CLOSED");
        });

        b.Entity<Transaction>(e =>
        {
            e.ToTable("transactions");
            e.HasOne<TransferSession>().WithMany().HasForeignKey(x => x.SessionId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.SenderUserId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.RecipientUserId);
            e.HasOne<BankDirectoryAccount>().WithMany().HasForeignKey(x => x.RecipientBankAccountId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.MarkedScamBy);
            e.Property(x => x.RecipientKey).HasMaxLength(40);
            e.Property(x => x.Note).HasMaxLength(200);
            In(e, "type", "TRANSFER", "GRANT", "INCOME");
            In(e, "recipient_type", "WALLET", "BANK");
            In(e, "status", "DRAFT", "VERIFYING", "GUARDIAN_PENDING", "APPROVED", "SELF_CONFIRM_AVAILABLE",
                "AWAITING_PIN", "COMPLETED", "CANCELLED", "EXPIRED");
            In(e, "final_decision", "ALLOW", "WARN", "AI_VERIFY", "GUARDIAN_REQUIRED");
            In(e, "completed_via", "PIN", "GUARDIAN_APPROVAL", "SELF_CONFIRM");
            In(e, "ai_hold_source", "VERDICT", "CARRY_OVER");
            e.ToTable(t => t.HasCheckConstraint("ck_transactions_amount_positive", "amount > 0"));
            // Daily accumulation (BR-05) and history lookups.
            e.HasIndex(x => new { x.SenderUserId, x.RecipientKey, x.CompletedAt });
        });

        b.Entity<Assessment>(e =>
        {
            e.ToTable("assessments");
            e.HasOne<Transaction>().WithMany().HasForeignKey(x => x.TransactionId);
            e.Property(x => x.Signals).HasColumnType("jsonb");
            e.Property(x => x.RulesApplied).HasColumnType("jsonb");
            e.Property(x => x.Reasons).HasColumnType("jsonb");
            In(e, "kind", "FINAL", "VERIFY_RESULT", "FALLBACK");
            In(e, "mode", "BASE", "SAFE");
            In(e, "decision", "ALLOW", "WARN", "AI_VERIFY", "GUARDIAN_REQUIRED");
            In(e, "familiarity", "FAMILIAR", "PREVIOUS", "NEW");
        });

        b.Entity<ChatCheck>(e =>
        {
            e.ToTable("chat_checks");
            e.HasOne<TransferSession>().WithMany().HasForeignKey(x => x.SessionId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            e.Property(x => x.ScamSignals).HasColumnType("jsonb");
            e.HasIndex(x => new { x.UserId, x.CreatedAt }); // daily limit (BR-08)
            e.Property(x => x.Summary).HasMaxLength(500);
            In(e, "input_type", "IMAGE", "TEXT");
            In(e, "status", "PROCESSING", "DONE", "FAILED");
        });

        b.Entity<Verification>(e =>
        {
            e.ToTable("verifications");
            e.HasOne<Transaction>().WithMany().HasForeignKey(x => x.TransactionId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            e.HasIndex(x => x.TransactionId).IsUnique();
            e.HasIndex(x => new { x.UserId, x.SubmittedAt }); // daily limit (BR-08)
            e.Property(x => x.Signals).HasColumnType("jsonb");
            e.Property(x => x.MemoryFeatures).HasColumnType("jsonb");
            In(e, "start_decision", "AI_VERIFY", "GUARDIAN_REQUIRED");
            In(e, "purpose", "GOODS", "FAMILY", "DEPOSIT_SERVICE", "INVESTMENT", "GOVERNMENT", "ONLINE_JOB", "OTHER");
            In(e, "input_type", "TEXT", "IMAGE", "TEXT_IMAGE");
            In(e, "verdict", "PLAUSIBLE", "UNCERTAIN", "SCAM_LIKELY");
            In(e, "verdict_source", "LLM", "FALLBACK_ERROR", "FALLBACK_TIMEOUT", "FALLBACK_TOO_SHORT", "FALLBACK_LIMIT");
            In(e, "scenario_type", "NONE", "AUTHORITY_IMPERSONATION", "ONLINE_JOB", "INVESTMENT", "FAKE_RELATIVE", "DEPOSIT_RENTAL", "FAKE_GOODS", "LOAN_FEE", "ROMANCE", "OTHER_SCAM");
            In(e, "outcome", "WARN", "GUARDIAN_REQUIRED");
            In(e, "status", "IN_PROGRESS", "PROCESSING", "DONE", "CANCELLED");
        });

        b.Entity<ContextMemory>(e =>
        {
            e.ToTable("context_memories");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            e.HasOne<Transaction>().WithMany().HasForeignKey(x => x.SourceTransactionId);
            e.Property(x => x.RecipientKey).HasMaxLength(40);
            In(e, "purpose", "GOODS", "FAMILY", "DEPOSIT_SERVICE", "INVESTMENT", "GOVERNMENT", "ONLINE_JOB", "OTHER");
            In(e, "relation", "FAMILY", "FRIEND", "LANDLORD", "SUPPLIER", "SHOP", "SERVICE", "AUTHORITY", "EMPLOYER", "STRANGER", "UNKNOWN");
            In(e, "scenario_type", "NONE", "AUTHORITY_IMPERSONATION", "ONLINE_JOB", "INVESTMENT", "FAKE_RELATIVE", "DEPOSIT_RENTAL", "FAKE_GOODS", "LOAN_FEE", "ROMANCE", "OTHER_SCAM");
        });

        b.Entity<GuardianRequest>(e =>
        {
            e.ToTable("guardian_requests");
            e.HasOne<Transaction>().WithMany().HasForeignKey(x => x.TransactionId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ProtectedUserId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedBy);
            e.Property(x => x.ChatSignalsSnapshot).HasColumnType("jsonb");
            e.Property(x => x.AiSummarySnapshot).HasColumnType("jsonb");
            In(e, "status", "PENDING", "APPROVED", "REJECTED", "WAIT_EXPIRED", "WITHDRAWN");
            e.Property(x => x.Round).HasDefaultValue(1);
            e.HasIndex(x => new { x.TransactionId, x.Round }).IsUnique(); // one row per send (docs 3.11)
            e.HasIndex(x => x.ProtectedUserId).IsUnique().HasFilter("status = 'PENDING'"); // BR-16
            e.HasIndex(x => new { x.Status, x.WaitUntil });
            e.HasIndex(x => new { x.Status, x.RemindAt });
        });

        b.Entity<GuardianRequestTarget>(e =>
        {
            e.ToTable("guardian_request_targets");
            e.HasKey(x => new { x.RequestId, x.GuardianUserId });
            e.HasOne<GuardianRequest>().WithMany().HasForeignKey(x => x.RequestId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.GuardianUserId);
            In(e, "delivery_status", "SENT", "FAILED");
        });

        b.Entity<ProtectionChangeRequest>(e =>
        {
            e.ToTable("protection_change_requests");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedBy);
            e.Property(x => x.Payload).HasColumnType("jsonb");
            In(e, "change_type", "DISABLE_SAFE_MODE", "RAISE_THRESHOLD", "SHORTEN_WAIT", "REMOVE_GUARDIAN");
            In(e, "status", "PENDING", "APPLIED", "REJECTED", "WITHDRAWN");
            In(e, "applied_via", "GUARDIAN_APPROVAL", "TIMEOUT");
            e.HasIndex(x => x.UserId).IsUnique().HasFilter("status = 'PENDING'"); // BR-19
        });

        b.Entity<Notification>(e =>
        {
            e.ToTable("notifications");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.RecipientUserId);
            e.Property(x => x.TemplateCode).HasMaxLength(10);
            e.Property(x => x.Variant).HasMaxLength(20);
            e.Property(x => x.Payload).HasColumnType("jsonb");
            In(e, "action_type", "GUARDIAN_REQUEST", "CHANGE_REQUEST", "INVITATION", "TRANSACTION");
            e.HasIndex(x => new { x.RecipientUserId, x.CreatedAt });
        });

        b.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId);
            e.Property(x => x.Action).HasMaxLength(50);
            e.Property(x => x.EntityType).HasMaxLength(30);
            e.Property(x => x.Details).HasColumnType("jsonb");
        });

        // Rules for every table: uuid keys are generated in code, created_at defaults to now(),
        // is_seed defaults to false, and no cascading deletes (demo reset deletes in order).
        foreach (var t in b.Model.GetEntityTypes())
        {
            var ent = b.Entity(t.ClrType);
            if (t.FindProperty("Id") is { ClrType: var idType } && idType == typeof(Guid))
                ent.Property("Id").ValueGeneratedNever();
            ent.Property("CreatedAt").HasDefaultValueSql("now()");
            if (t.FindProperty("IsSeed") is not null) ent.Property("IsSeed").HasDefaultValue(false);
            foreach (var fk in t.GetForeignKeys()) fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }

    // CHECK (column IN (...)); a nullable column passes the check when NULL.
    private static void In<T>(EntityTypeBuilder<T> e, string column, params string[] values) where T : class =>
        e.ToTable(t => t.HasCheckConstraint(
            $"ck_{e.Metadata.GetTableName()}_{column}",
            $"{column} IN ({string.Join(", ", values.Select(v => $"'{v}'"))})"));
}
