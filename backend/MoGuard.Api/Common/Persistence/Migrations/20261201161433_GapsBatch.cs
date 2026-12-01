using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoGuard.Api.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GapsBatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "variant",
                table: "notifications",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "variant",
                table: "notifications");
        }
    }
}
