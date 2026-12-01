using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoGuard.Api.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddContextMemories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "context_memories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipient_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    source_transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                    purpose = table.Column<string>(type: "text", nullable: false),
                    relation = table.Column<string>(type: "text", nullable: false),
                    is_recurring = table.Column<bool>(type: "boolean", nullable: false),
                    scenario_type = table.Column<string>(type: "text", nullable: false),
                    is_seed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_context_memories", x => x.id);
                    table.CheckConstraint("ck_context_memories_purpose", "purpose IN ('GOODS', 'FAMILY', 'DEPOSIT_SERVICE', 'INVESTMENT', 'GOVERNMENT', 'ONLINE_JOB', 'OTHER')");
                    table.CheckConstraint("ck_context_memories_relation", "relation IN ('FAMILY', 'FRIEND', 'LANDLORD', 'SUPPLIER', 'SHOP', 'SERVICE', 'AUTHORITY', 'EMPLOYER', 'STRANGER', 'UNKNOWN')");
                    table.CheckConstraint("ck_context_memories_scenario_type", "scenario_type IN ('NONE', 'AUTHORITY_IMPERSONATION', 'ONLINE_JOB', 'INVESTMENT', 'FAKE_RELATIVE', 'DEPOSIT_RENTAL', 'FAKE_GOODS', 'LOAN_FEE', 'ROMANCE', 'OTHER_SCAM')");
                    table.ForeignKey(
                        name: "fk_context_memories_transactions_source_transaction_id",
                        column: x => x.source_transaction_id,
                        principalTable: "transactions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_context_memories_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_context_memories_source_transaction_id",
                table: "context_memories",
                column: "source_transaction_id");

            migrationBuilder.CreateIndex(
                name: "ix_context_memories_user_id",
                table: "context_memories",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "context_memories");
        }
    }
}
