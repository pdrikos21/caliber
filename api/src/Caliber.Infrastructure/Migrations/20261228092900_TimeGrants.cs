using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caliber.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TimeGrants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ExtraMinutes",
                table: "CandidateInvitations",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ExtraPercent",
                table: "CandidateInvitations",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ExtraMinutes",
                table: "Attempts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ExtraPercent",
                table: "Attempts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "TimeGrants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvitationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Percent = table.Column<int>(type: "int", nullable: false),
                    Minutes = table.Column<int>(type: "int", nullable: false),
                    GivenBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GivenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimeGrants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TimeGrants_CandidateInvitations_InvitationId",
                        column: x => x.InvitationId,
                        principalTable: "CandidateInvitations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TimeGrants_Users_GivenBy",
                        column: x => x.GivenBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TimeGrants_GivenBy",
                table: "TimeGrants",
                column: "GivenBy");

            migrationBuilder.CreateIndex(
                name: "IX_TimeGrants_InvitationId",
                table: "TimeGrants",
                column: "InvitationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TimeGrants");

            migrationBuilder.DropColumn(
                name: "ExtraMinutes",
                table: "CandidateInvitations");

            migrationBuilder.DropColumn(
                name: "ExtraPercent",
                table: "CandidateInvitations");

            migrationBuilder.DropColumn(
                name: "ExtraMinutes",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "ExtraPercent",
                table: "Attempts");
        }
    }
}
