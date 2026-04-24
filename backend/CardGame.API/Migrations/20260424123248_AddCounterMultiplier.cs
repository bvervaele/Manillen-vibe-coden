using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardGame.API.Migrations
{
    /// <inheritdoc />
    public partial class AddCounterMultiplier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CounterPhase",
                table: "Games",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Multiplier",
                table: "Games",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CounterPhase",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "Multiplier",
                table: "Games");
        }
    }
}
