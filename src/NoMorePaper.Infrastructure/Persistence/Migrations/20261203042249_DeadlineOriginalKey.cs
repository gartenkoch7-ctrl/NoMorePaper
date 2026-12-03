using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NoMorePaper.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DeadlineOriginalKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "original_due",
                table: "deadlines",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "original_kind",
                table: "deadlines",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "original_due",
                table: "deadlines");

            migrationBuilder.DropColumn(
                name: "original_kind",
                table: "deadlines");
        }
    }
}
