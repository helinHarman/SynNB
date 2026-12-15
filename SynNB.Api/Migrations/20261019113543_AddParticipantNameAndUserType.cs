using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SynNB.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddParticipantNameAndUserType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FullName",
                table: "Participants",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
    name: "UserType",
    table: "Participants",
    type: "text",
    nullable: false,
    defaultValue: "Anonymous");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FullName",
                table: "Participants");

            migrationBuilder.DropColumn(
                name: "UserType",
                table: "Participants");
        }
    }
}
