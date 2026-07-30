using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dwarf3MediaManager.Core.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Sessions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DedupKey = table.Column<string>(type: "TEXT", nullable: false),
                    Camera = table.Column<string>(type: "TEXT", nullable: false),
                    IsMosaic = table.Column<bool>(type: "INTEGER", nullable: false),
                    TargetName = table.Column<string>(type: "TEXT", nullable: true),
                    ExposureRaw = table.Column<string>(type: "TEXT", nullable: true),
                    ExposureSeconds = table.Column<double>(type: "REAL", nullable: true),
                    Gain = table.Column<int>(type: "INTEGER", nullable: true),
                    Binning = table.Column<string>(type: "TEXT", nullable: true),
                    IrMode = table.Column<string>(type: "TEXT", nullable: true),
                    MinTempC = table.Column<int>(type: "INTEGER", nullable: true),
                    MaxTempC = table.Column<int>(type: "INTEGER", nullable: true),
                    Ra = table.Column<double>(type: "REAL", nullable: true),
                    Dec = table.Column<double>(type: "REAL", nullable: true),
                    ShotsTaken = table.Column<int>(type: "INTEGER", nullable: true),
                    ShotsStacked = table.Column<int>(type: "INTEGER", nullable: true),
                    ShotsToTake = table.Column<int>(type: "INTEGER", nullable: true),
                    CaptureTimestamp = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SourcePath = table.Column<string>(type: "TEXT", nullable: false),
                    ImportedPath = table.Column<string>(type: "TEXT", nullable: false),
                    ThumbnailPath = table.Column<string>(type: "TEXT", nullable: true),
                    RawShotsInfoJson = table.Column<string>(type: "TEXT", nullable: true),
                    ImportStatus = table.Column<string>(type: "TEXT", nullable: false),
                    ImportedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SizeBytes = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sessions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_DedupKey",
                table: "Sessions",
                column: "DedupKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Sessions");
        }
    }
}
