using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardGame.API.Migrations
{
    /// <inheritdoc />
    public partial class ManillenRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DealerSeat",
                table: "Games",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TrickNumber",
                table: "Games",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TrumpChosenBy",
                table: "Games",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "WaitingForTrump",
                table: "Games",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DealerSeat",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "TrickNumber",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "TrumpChosenBy",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "WaitingForTrump",
                table: "Games");
        }
    }
}
