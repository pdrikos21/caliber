using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caliber.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Similarity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "KnowsOfSimilarity",
                table: "Attempts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SimilarityFrom",
                table: "Assessments",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "KnowsOfSimilarity",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "SimilarityFrom",
                table: "Assessments");
        }
    }
}
