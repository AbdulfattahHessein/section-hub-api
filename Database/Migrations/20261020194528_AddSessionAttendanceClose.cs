using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class AddSessionAttendanceClose : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AttendanceClosedAt",
                table: "ActualSectionSessions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AttendanceClosedBy_Id",
                table: "ActualSectionSessions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttendanceEditReason",
                table: "ActualSectionSessions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ActualSectionSessions_AttendanceClosedBy_Id",
                table: "ActualSectionSessions",
                column: "AttendanceClosedBy_Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ActualSectionSessions_Users_AttendanceClosedBy_Id",
                table: "ActualSectionSessions",
                column: "AttendanceClosedBy_Id",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ActualSectionSessions_Users_AttendanceClosedBy_Id",
                table: "ActualSectionSessions");

            migrationBuilder.DropIndex(
                name: "IX_ActualSectionSessions_AttendanceClosedBy_Id",
                table: "ActualSectionSessions");

            migrationBuilder.DropColumn(
                name: "AttendanceClosedAt",
                table: "ActualSectionSessions");

            migrationBuilder.DropColumn(
                name: "AttendanceClosedBy_Id",
                table: "ActualSectionSessions");

            migrationBuilder.DropColumn(
                name: "AttendanceEditReason",
                table: "ActualSectionSessions");
        }
    }
}
