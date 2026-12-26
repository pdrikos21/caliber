using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caliber.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Measurements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CpuTimeMs",
                table: "TestResults",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PeakMemoryKb",
                table: "TestResults",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "JudgingTimeMs",
                table: "Submissions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RejudgedAt",
                table: "Submissions",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CpuTimeMs",
                table: "TestResults");

            migrationBuilder.DropColumn(
                name: "PeakMemoryKb",
                table: "TestResults");

            migrationBuilder.DropColumn(
                name: "JudgingTimeMs",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "RejudgedAt",
                table: "Submissions");
        }
    }
}
