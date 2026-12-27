using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dwarf3MediaManager.Core.Migrations
{
    /// <inheritdoc />
    public partial class AddHeroImagePath : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "HeroImagePath",
                table: "Sessions",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HeroImagePath",
                table: "Sessions");
        }
    }
}
