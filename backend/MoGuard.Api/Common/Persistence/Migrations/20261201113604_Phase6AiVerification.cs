using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoGuard.Api.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase6AiVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_verifications_status",
                table: "verifications");

            migrationBuilder.DropIndex(
                name: "ix_chat_checks_user_id",
                table: "chat_checks");

            migrationBuilder.RenameColumn(
                name: "questions",
                table: "verifications",
                newName: "signals");

            migrationBuilder.RenameColumn(
                name: "answers",
                table: "verifications",
                newName: "memory_features");

            migrationBuilder.AddColumn<bool>(
                name: "ai_hold",
                table: "verifications",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "completed_at",
                table: "verifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "guardian_summary",
                table: "verifications",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "image_count",
                table: "verifications",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "input_type",
                table: "verifications",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scenario_type",
                table: "verifications",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "start_decision",
                table: "verifications",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "story_length",
                table: "verifications",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "submitted_at",
                table: "verifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "user_id",
                table: "verifications",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "verdict",
                table: "verifications",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "verdict_source",
                table: "verifications",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ai_hold",
                table: "transactions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ai_hold_source",
                table: "transactions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ai_hold",
                table: "guardian_requests",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ai_summary_snapshot",
                table: "guardian_requests",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "summary",
                table: "chat_checks",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_verifications_user_id_submitted_at",
                table: "verifications",
                columns: new[] { "user_id", "submitted_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_verifications_input_type",
                table: "verifications",
                sql: "input_type IN ('TEXT', 'IMAGE', 'TEXT_IMAGE')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_verifications_scenario_type",
                table: "verifications",
                sql: "scenario_type IN ('NONE', 'AUTHORITY_IMPERSONATION', 'ONLINE_JOB', 'INVESTMENT', 'FAKE_RELATIVE', 'DEPOSIT_RENTAL', 'FAKE_GOODS', 'LOAN_FEE', 'ROMANCE', 'OTHER_SCAM')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_verifications_start_decision",
                table: "verifications",
                sql: "start_decision IN ('AI_VERIFY', 'GUARDIAN_REQUIRED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_verifications_status",
                table: "verifications",
                sql: "status IN ('IN_PROGRESS', 'PROCESSING', 'DONE', 'CANCELLED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_verifications_verdict",
                table: "verifications",
                sql: "verdict IN ('PLAUSIBLE', 'UNCERTAIN', 'SCAM_LIKELY')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_verifications_verdict_source",
                table: "verifications",
                sql: "verdict_source IN ('LLM', 'FALLBACK_ERROR', 'FALLBACK_TIMEOUT', 'FALLBACK_TOO_SHORT', 'FALLBACK_LIMIT')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_transactions_ai_hold_source",
                table: "transactions",
                sql: "ai_hold_source IN ('VERDICT', 'CARRY_OVER')");

            migrationBuilder.CreateIndex(
                name: "ix_chat_checks_user_id_created_at",
                table: "chat_checks",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.AddForeignKey(
                name: "fk_verifications_users_user_id",
                table: "verifications",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_verifications_users_user_id",
                table: "verifications");

            migrationBuilder.DropIndex(
                name: "ix_verifications_user_id_submitted_at",
                table: "verifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_verifications_input_type",
                table: "verifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_verifications_scenario_type",
                table: "verifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_verifications_start_decision",
                table: "verifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_verifications_status",
                table: "verifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_verifications_verdict",
                table: "verifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_verifications_verdict_source",
                table: "verifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_transactions_ai_hold_source",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_chat_checks_user_id_created_at",
                table: "chat_checks");

            migrationBuilder.DropColumn(
                name: "ai_hold",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "completed_at",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "guardian_summary",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "image_count",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "input_type",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "scenario_type",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "start_decision",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "story_length",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "submitted_at",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "verdict",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "verdict_source",
                table: "verifications");

            migrationBuilder.DropColumn(
                name: "ai_hold",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "ai_hold_source",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "ai_hold",
                table: "guardian_requests");

            migrationBuilder.DropColumn(
                name: "ai_summary_snapshot",
                table: "guardian_requests");

            migrationBuilder.DropColumn(
                name: "summary",
                table: "chat_checks");

            migrationBuilder.RenameColumn(
                name: "signals",
                table: "verifications",
                newName: "questions");

            migrationBuilder.RenameColumn(
                name: "memory_features",
                table: "verifications",
                newName: "answers");

            migrationBuilder.AddCheckConstraint(
                name: "ck_verifications_status",
                table: "verifications",
                sql: "status IN ('IN_PROGRESS', 'DONE', 'CANCELLED')");

            migrationBuilder.CreateIndex(
                name: "ix_chat_checks_user_id",
                table: "chat_checks",
                column: "user_id");
        }
    }
}
