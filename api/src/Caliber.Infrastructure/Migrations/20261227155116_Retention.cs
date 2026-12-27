using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caliber.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Retention : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DeletesAfterDays",
                table: "Attempts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeletesAfterDays",
                table: "Assessments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletesFrom",
                table: "Assessments",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeletesAfterDays",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "DeletesAfterDays",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "DeletesFrom",
                table: "Assessments");
        }
    }
}
