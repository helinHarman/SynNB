using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SynNB.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTotalDurationToTestSession : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "TotalDurationMs",
                table: "TestSessions",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TotalDurationMs",
                table: "TestSessions");
        }
    }
}
