using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caliber.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class QuestionTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "QuestionPosition",
                table: "Attempts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "QuestionStartedAt",
                table: "Attempts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsTimedPerQuestion",
                table: "Assessments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Minutes",
                table: "AssessmentQuestions",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AssessmentLanguages",
                columns: table => new
                {
                    LanguageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssessmentLanguages", x => new { x.AssessmentId, x.LanguageId });
                    table.ForeignKey(
                        name: "FK_AssessmentLanguages_Assessments_AssessmentId",
                        column: x => x.AssessmentId,
                        principalTable: "Assessments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssessmentLanguages_Languages_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Languages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AssessmentQuestionLanguages",
                columns: table => new
                {
                    LanguageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssessmentQuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssessmentQuestionLanguages", x => new { x.AssessmentQuestionId, x.LanguageId });
                    table.ForeignKey(
                        name: "FK_AssessmentQuestionLanguages_AssessmentQuestions_AssessmentQuestionId",
                        column: x => x.AssessmentQuestionId,
                        principalTable: "AssessmentQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssessmentQuestionLanguages_Languages_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Languages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentLanguages_LanguageId",
                table: "AssessmentLanguages",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentQuestionLanguages_LanguageId",
                table: "AssessmentQuestionLanguages",
                column: "LanguageId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssessmentLanguages");

            migrationBuilder.DropTable(
                name: "AssessmentQuestionLanguages");

            migrationBuilder.DropColumn(
                name: "QuestionPosition",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "QuestionStartedAt",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "IsTimedPerQuestion",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "Minutes",
                table: "AssessmentQuestions");
        }
    }
}
