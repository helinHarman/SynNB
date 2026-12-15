using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SynNB.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddUserIdToTestSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "UserId",
                table: "TestSessions",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TestSessions_UserId",
                table: "TestSessions",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_TestSessions_Users_UserId",
                table: "TestSessions",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TestSessions_Users_UserId",
                table: "TestSessions");

            migrationBuilder.DropIndex(
                name: "IX_TestSessions_UserId",
                table: "TestSessions");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "TestSessions");
        }
    }
}
