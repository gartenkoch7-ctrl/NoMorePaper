using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NoMorePaper.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AlertSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "alert_settings",
                columns: table => new
                {
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price_increase = table.Column<bool>(type: "boolean", nullable: false),
                    high_usage = table.Column<bool>(type: "boolean", nullable: false),
                    prepayment = table.Column<bool>(type: "boolean", nullable: false),
                    high_usage_factor = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    prepayment_threshold = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_alert_settings", x => x.account_id);
                    table.ForeignKey(
                        name: "FK_alert_settings_users_account_id",
                        column: x => x.account_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alert_settings");
        }
    }
}
