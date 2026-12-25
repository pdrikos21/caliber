using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caliber.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CandidateComparison : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ComparisonFrom",
                table: "Assessments",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ComparisonFrom",
                table: "Assessments");
        }
    }
}
