using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caliber.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Scores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Score",
                table: "Submissions",
                type: "decimal(6,2)",
                precision: 6,
                scale: 2,
                nullable: true);

            // Submissions that were judged before there were points get them here, by the same rule as in Grading.
            migrationBuilder.Sql(
                @"UPDATE s
                SET Score = ROUND(CAST(q.Points AS decimal(18, 6)) * passed.Weight / total.Weight, 2, 1)
                FROM Submissions AS s
                JOIN AssessmentQuestions AS q ON q.Id = s.QuestionId
                CROSS APPLY (
                    SELECT SUM(t.Weight) AS Weight
                    FROM TestCases AS t
                    WHERE t.ProblemVersionId = s.ProblemVersionId) AS total
                CROSS APPLY (
                    SELECT COALESCE(SUM(t.Weight), 0) AS Weight
                    FROM TestResults AS r
                    JOIN TestCases AS t ON t.Id = r.TestCaseId
                    WHERE r.SubmissionId = s.Id AND r.Verdict = 'Accepted') AS passed
                WHERE s.Status = 'Completed'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Score",
                table: "Submissions");
        }
    }
}
