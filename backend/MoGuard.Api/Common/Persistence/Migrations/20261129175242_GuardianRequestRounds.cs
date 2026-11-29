using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoGuard.Api.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GuardianRequestRounds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_guardian_requests_transaction_id",
                table: "guardian_requests");

            migrationBuilder.AddColumn<int>(
                name: "round",
                table: "guardian_requests",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "ix_guardian_requests_transaction_id_round",
                table: "guardian_requests",
                columns: new[] { "transaction_id", "round" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_guardian_requests_transaction_id_round",
                table: "guardian_requests");

            migrationBuilder.DropColumn(
                name: "round",
                table: "guardian_requests");

            migrationBuilder.CreateIndex(
                name: "ix_guardian_requests_transaction_id",
                table: "guardian_requests",
                column: "transaction_id",
                unique: true);
        }
    }
}
