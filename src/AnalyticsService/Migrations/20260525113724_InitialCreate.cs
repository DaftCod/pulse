using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnalyticsService.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "analytics");

            migrationBuilder.CreateTable(
                name: "ClickEvents",
                schema: "analytics",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ShortCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    OriginalUrl = table.Column<string>(type: "text", nullable: false),
                    ClickedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UserAgent = table.Column<string>(type: "text", nullable: true),
                    IpAddress = table.Column<string>(type: "text", nullable: true),
                    Referer = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClickEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LinkStats",
                schema: "analytics",
                columns: table => new
                {
                    ShortCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    OriginalUrl = table.Column<string>(type: "text", nullable: false),
                    TotalClicks = table.Column<long>(type: "bigint", nullable: false),
                    LastClickedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LinkStats", x => x.ShortCode);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClickEvents_ClickedAt",
                schema: "analytics",
                table: "ClickEvents",
                column: "ClickedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ClickEvents_ShortCode",
                schema: "analytics",
                table: "ClickEvents",
                column: "ShortCode");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClickEvents",
                schema: "analytics");

            migrationBuilder.DropTable(
                name: "LinkStats",
                schema: "analytics");
        }
    }
}
