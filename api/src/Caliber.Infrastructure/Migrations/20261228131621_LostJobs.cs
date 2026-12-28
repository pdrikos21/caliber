using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caliber.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LostJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Submissions_Status",
                table: "Submissions",
                column: "Status",
                filter: "[Status] = N'Queued'");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_SubjectId",
                table: "OutboxMessages",
                column: "SubjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Submissions_Status",
                table: "Submissions");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_SubjectId",
                table: "OutboxMessages");
        }
    }
}
