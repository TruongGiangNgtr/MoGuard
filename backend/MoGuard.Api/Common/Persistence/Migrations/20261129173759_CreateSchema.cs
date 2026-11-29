using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoGuard.Api.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CreateSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "bank_directory_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    bank_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    account_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    holder_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    category = table.Column<string>(type: "text", nullable: false),
                    scenario_tag = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bank_directory_accounts", x => x.id);
                    table.CheckConstraint("ck_bank_directory_accounts_category", "category IN ('UTILITY', 'LANDLORD', 'SHOP', 'SUPPLIER', 'INDIVIDUAL')");
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    phone = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    full_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: false),
                    pin_hash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    account_opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    persona_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    is_seed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    action = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    entity_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    details = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_logs", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_logs_users_actor_user_id",
                        column: x => x.actor_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "guardian_links",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    protected_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    relation_label = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    responded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    is_seed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_guardian_links", x => x.id);
                    table.CheckConstraint("ck_guardian_links_not_self", "protected_user_id <> guardian_user_id");
                    table.CheckConstraint("ck_guardian_links_status", "status IN ('INVITED', 'ACTIVE', 'DECLINED', 'REVOKED', 'LEFT', 'REMOVED')");
                    table.ForeignKey(
                        name: "fk_guardian_links_users_guardian_user_id",
                        column: x => x.guardian_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_guardian_links_users_protected_user_id",
                        column: x => x.protected_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipient_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    template_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    action_type = table.Column<string>(type: "text", nullable: true),
                    action_ref_id = table.Column<Guid>(type: "uuid", nullable: true),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notifications", x => x.id);
                    table.CheckConstraint("ck_notifications_action_type", "action_type IN ('GUARDIAN_REQUEST', 'CHANGE_REQUEST', 'INVITATION', 'TRANSACTION')");
                    table.ForeignKey(
                        name: "fk_notifications_users_recipient_user_id",
                        column: x => x.recipient_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "protection_change_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    change_type = table.Column<string>(type: "text", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    auto_apply_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    applied_via = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_protection_change_requests", x => x.id);
                    table.CheckConstraint("ck_protection_change_requests_applied_via", "applied_via IN ('GUARDIAN_APPROVAL', 'TIMEOUT')");
                    table.CheckConstraint("ck_protection_change_requests_change_type", "change_type IN ('DISABLE_SAFE_MODE', 'RAISE_THRESHOLD', 'SHORTEN_WAIT', 'REMOVE_GUARDIAN')");
                    table.CheckConstraint("ck_protection_change_requests_status", "status IN ('PENDING', 'APPLIED', 'REJECTED', 'WITHDRAWN')");
                    table.ForeignKey(
                        name: "fk_protection_change_requests_users_decided_by",
                        column: x => x.decided_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_protection_change_requests_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "protection_settings",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    safe_mode = table.Column<string>(type: "text", nullable: false),
                    wait_minutes = table.Column<int>(type: "integer", nullable: false, defaultValue: 60),
                    threshold_unusual = table.Column<long>(type: "bigint", nullable: true),
                    threshold_guardian = table.Column<long>(type: "bigint", nullable: true),
                    threshold_source = table.Column<string>(type: "text", nullable: false),
                    usual_amount_answer = table.Column<long>(type: "bigint", nullable: true),
                    initial_setup_done = table.Column<bool>(type: "boolean", nullable: false),
                    safe_mode_suggested = table.Column<bool>(type: "boolean", nullable: false),
                    thresholds_recalculated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_seed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_protection_settings", x => x.user_id);
                    table.CheckConstraint("ck_protection_settings_safe_mode", "safe_mode IN ('OFF', 'ON', 'PAUSED')");
                    table.CheckConstraint("ck_protection_settings_threshold_source", "threshold_source IN ('DEFAULT', 'AI', 'USER')");
                    table.CheckConstraint("ck_protection_settings_wait_minutes", "wait_minutes IN (30, 60, 120)");
                    table.ForeignKey(
                        name: "fk_protection_settings_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "threshold_history",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    threshold_unusual = table.Column<long>(type: "bigint", nullable: false),
                    threshold_guardian = table.Column<long>(type: "bigint", nullable: false),
                    source = table.Column<string>(type: "text", nullable: false),
                    is_seed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_threshold_history", x => x.id);
                    table.CheckConstraint("ck_threshold_history_source", "source IN ('DEFAULT', 'SETUP_AI', 'SETUP_USER', 'MONTHLY_AI', 'USER_DECREASE', 'CHANGE_REQUEST')");
                    table.ForeignKey(
                        name: "fk_threshold_history_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "transfer_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transfer_sessions", x => x.id);
                    table.CheckConstraint("ck_transfer_sessions_status", "status IN ('OPEN', 'CLOSED')");
                    table.ForeignKey(
                        name: "fk_transfer_sessions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "chat_checks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    input_type = table.Column<string>(type: "text", nullable: false),
                    image_count = table.Column<int>(type: "integer", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    scam_signals = table.Column<string>(type: "jsonb", nullable: true),
                    has_scam_signals = table.Column<bool>(type: "boolean", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chat_checks", x => x.id);
                    table.CheckConstraint("ck_chat_checks_input_type", "input_type IN ('IMAGE', 'TEXT')");
                    table.CheckConstraint("ck_chat_checks_status", "status IN ('PROCESSING', 'DONE', 'FAILED')");
                    table.ForeignKey(
                        name: "fk_chat_checks_transfer_sessions_session_id",
                        column: x => x.session_id,
                        principalTable: "transfer_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_checks_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    type = table.Column<string>(type: "text", nullable: false),
                    sender_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recipient_type = table.Column<string>(type: "text", nullable: false),
                    recipient_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recipient_bank_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recipient_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    final_decision = table.Column<string>(type: "text", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_via = table.Column<string>(type: "text", nullable: true),
                    marked_scam_by = table.Column<Guid>(type: "uuid", nullable: true),
                    marked_scam_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    is_seed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transactions", x => x.id);
                    table.CheckConstraint("ck_transactions_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_transactions_completed_via", "completed_via IN ('PIN', 'GUARDIAN_APPROVAL', 'SELF_CONFIRM')");
                    table.CheckConstraint("ck_transactions_final_decision", "final_decision IN ('ALLOW', 'WARN', 'AI_VERIFY', 'GUARDIAN_REQUIRED')");
                    table.CheckConstraint("ck_transactions_recipient_type", "recipient_type IN ('WALLET', 'BANK')");
                    table.CheckConstraint("ck_transactions_status", "status IN ('DRAFT', 'VERIFYING', 'GUARDIAN_PENDING', 'APPROVED', 'SELF_CONFIRM_AVAILABLE', 'AWAITING_PIN', 'COMPLETED', 'CANCELLED', 'EXPIRED')");
                    table.CheckConstraint("ck_transactions_type", "type IN ('TRANSFER', 'GRANT', 'INCOME')");
                    table.ForeignKey(
                        name: "fk_transactions_bank_directory_accounts_recipient_bank_account",
                        column: x => x.recipient_bank_account_id,
                        principalTable: "bank_directory_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transactions_transfer_sessions_session_id",
                        column: x => x.session_id,
                        principalTable: "transfer_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transactions_users_marked_scam_by",
                        column: x => x.marked_scam_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transactions_users_recipient_user_id",
                        column: x => x.recipient_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transactions_users_sender_user_id",
                        column: x => x.sender_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "assessments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    mode = table.Column<string>(type: "text", nullable: false),
                    decision = table.Column<string>(type: "text", nullable: false),
                    familiarity = table.Column<string>(type: "text", nullable: true),
                    compared_amount = table.Column<long>(type: "bigint", nullable: false),
                    threshold_unusual = table.Column<long>(type: "bigint", nullable: true),
                    threshold_guardian = table.Column<long>(type: "bigint", nullable: true),
                    signals = table.Column<string>(type: "jsonb", nullable: false),
                    rules_applied = table.Column<string>(type: "jsonb", nullable: false),
                    reasons = table.Column<string>(type: "jsonb", nullable: false),
                    has_red_warning = table.Column<bool>(type: "boolean", nullable: false),
                    engine_latency_ms = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assessments", x => x.id);
                    table.CheckConstraint("ck_assessments_decision", "decision IN ('ALLOW', 'WARN', 'AI_VERIFY', 'GUARDIAN_REQUIRED')");
                    table.CheckConstraint("ck_assessments_familiarity", "familiarity IN ('FAMILIAR', 'PREVIOUS', 'NEW')");
                    table.CheckConstraint("ck_assessments_kind", "kind IN ('FINAL', 'VERIFY_RESULT', 'FALLBACK')");
                    table.CheckConstraint("ck_assessments_mode", "mode IN ('BASE', 'SAFE')");
                    table.ForeignKey(
                        name: "fk_assessments_transactions_transaction_id",
                        column: x => x.transaction_id,
                        principalTable: "transactions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "guardian_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    protected_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    wait_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    remind_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reminded = table.Column<bool>(type: "boolean", nullable: false),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    approval_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    self_confirm_deadline = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    chat_signals_snapshot = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_guardian_requests", x => x.id);
                    table.CheckConstraint("ck_guardian_requests_status", "status IN ('PENDING', 'APPROVED', 'REJECTED', 'WAIT_EXPIRED', 'WITHDRAWN')");
                    table.ForeignKey(
                        name: "fk_guardian_requests_transactions_transaction_id",
                        column: x => x.transaction_id,
                        principalTable: "transactions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_guardian_requests_users_decided_by",
                        column: x => x.decided_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_guardian_requests_users_protected_user_id",
                        column: x => x.protected_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "verifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purpose = table.Column<string>(type: "text", nullable: true),
                    questions = table.Column<string>(type: "jsonb", nullable: true),
                    answers = table.Column<string>(type: "jsonb", nullable: true),
                    outcome = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_verifications", x => x.id);
                    table.CheckConstraint("ck_verifications_outcome", "outcome IN ('WARN', 'GUARDIAN_REQUIRED')");
                    table.CheckConstraint("ck_verifications_purpose", "purpose IN ('GOODS', 'FAMILY', 'DEPOSIT_SERVICE', 'INVESTMENT', 'GOVERNMENT', 'ONLINE_JOB', 'OTHER')");
                    table.CheckConstraint("ck_verifications_status", "status IN ('IN_PROGRESS', 'DONE', 'CANCELLED')");
                    table.ForeignKey(
                        name: "fk_verifications_transactions_transaction_id",
                        column: x => x.transaction_id,
                        principalTable: "transactions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "guardian_request_targets",
                columns: table => new
                {
                    request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    delivery_status = table.Column<string>(type: "text", nullable: false),
                    seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_guardian_request_targets", x => new { x.request_id, x.guardian_user_id });
                    table.CheckConstraint("ck_guardian_request_targets_delivery_status", "delivery_status IN ('SENT', 'FAILED')");
                    table.ForeignKey(
                        name: "fk_guardian_request_targets_guardian_requests_request_id",
                        column: x => x.request_id,
                        principalTable: "guardian_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_guardian_request_targets_users_guardian_user_id",
                        column: x => x.guardian_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_assessments_transaction_id",
                table: "assessments",
                column: "transaction_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_actor_user_id",
                table: "audit_logs",
                column: "actor_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_bank_directory_accounts_bank_code_account_number",
                table: "bank_directory_accounts",
                columns: new[] { "bank_code", "account_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_chat_checks_session_id",
                table: "chat_checks",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "ix_chat_checks_user_id",
                table: "chat_checks",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_guardian_links_guardian_user_id",
                table: "guardian_links",
                column: "guardian_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_guardian_links_protected_user_id_guardian_user_id",
                table: "guardian_links",
                columns: new[] { "protected_user_id", "guardian_user_id" },
                unique: true,
                filter: "status IN ('INVITED', 'ACTIVE')");

            migrationBuilder.CreateIndex(
                name: "ix_guardian_request_targets_guardian_user_id",
                table: "guardian_request_targets",
                column: "guardian_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_guardian_requests_decided_by",
                table: "guardian_requests",
                column: "decided_by");

            migrationBuilder.CreateIndex(
                name: "ix_guardian_requests_protected_user_id",
                table: "guardian_requests",
                column: "protected_user_id",
                unique: true,
                filter: "status = 'PENDING'");

            migrationBuilder.CreateIndex(
                name: "ix_guardian_requests_status_remind_at",
                table: "guardian_requests",
                columns: new[] { "status", "remind_at" });

            migrationBuilder.CreateIndex(
                name: "ix_guardian_requests_status_wait_until",
                table: "guardian_requests",
                columns: new[] { "status", "wait_until" });

            migrationBuilder.CreateIndex(
                name: "ix_guardian_requests_transaction_id",
                table: "guardian_requests",
                column: "transaction_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_notifications_recipient_user_id_created_at",
                table: "notifications",
                columns: new[] { "recipient_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_protection_change_requests_decided_by",
                table: "protection_change_requests",
                column: "decided_by");

            migrationBuilder.CreateIndex(
                name: "ix_protection_change_requests_user_id",
                table: "protection_change_requests",
                column: "user_id",
                unique: true,
                filter: "status = 'PENDING'");

            migrationBuilder.CreateIndex(
                name: "ix_threshold_history_user_id",
                table: "threshold_history",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_marked_scam_by",
                table: "transactions",
                column: "marked_scam_by");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_recipient_bank_account_id",
                table: "transactions",
                column: "recipient_bank_account_id");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_recipient_user_id",
                table: "transactions",
                column: "recipient_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_sender_user_id_recipient_key_completed_at",
                table: "transactions",
                columns: new[] { "sender_user_id", "recipient_key", "completed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_transactions_session_id",
                table: "transactions",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "ix_transfer_sessions_user_id",
                table: "transfer_sessions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_users_persona_code",
                table: "users",
                column: "persona_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_phone",
                table: "users",
                column: "phone",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_verifications_transaction_id",
                table: "verifications",
                column: "transaction_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "assessments");

            migrationBuilder.DropTable(
                name: "audit_logs");

            migrationBuilder.DropTable(
                name: "chat_checks");

            migrationBuilder.DropTable(
                name: "guardian_links");

            migrationBuilder.DropTable(
                name: "guardian_request_targets");

            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "protection_change_requests");

            migrationBuilder.DropTable(
                name: "protection_settings");

            migrationBuilder.DropTable(
                name: "threshold_history");

            migrationBuilder.DropTable(
                name: "verifications");

            migrationBuilder.DropTable(
                name: "guardian_requests");

            migrationBuilder.DropTable(
                name: "transactions");

            migrationBuilder.DropTable(
                name: "bank_directory_accounts");

            migrationBuilder.DropTable(
                name: "transfer_sessions");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
