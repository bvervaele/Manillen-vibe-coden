using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardGame.API.Migrations
{
    /// <inheritdoc />
    public partial class AddPrivateLobby : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPrivate",
                table: "Lobbies",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsPrivate",
                table: "Lobbies");
        }
    }
}
