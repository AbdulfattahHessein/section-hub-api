using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class AddSessionMakeupLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MakeupForSessionId",
                table: "ActualSectionSessions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ActualSectionSessions_MakeupForSessionId",
                table: "ActualSectionSessions",
                column: "MakeupForSessionId",
                unique: true,
                filter: "[MakeupForSessionId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ActualSectionSessions_ActualSectionSessions_MakeupForSessionId",
                table: "ActualSectionSessions",
                column: "MakeupForSessionId",
                principalTable: "ActualSectionSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ActualSectionSessions_ActualSectionSessions_MakeupForSessionId",
                table: "ActualSectionSessions");

            migrationBuilder.DropIndex(
                name: "IX_ActualSectionSessions_MakeupForSessionId",
                table: "ActualSectionSessions");

            migrationBuilder.DropColumn(
                name: "MakeupForSessionId",
                table: "ActualSectionSessions");
        }
    }
}
