using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class AddCheckInHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CheckInWindowMinutes",
                table: "AttendanceSettings",
                type: "int",
                nullable: false,
                defaultValue: 20);

            migrationBuilder.AddColumn<string>(
                name: "CheckInIp",
                table: "AttendanceRecords",
                type: "nvarchar(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PublicId",
                table: "AttendanceCheckInCodes",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCheckInCodes_PublicId",
                table: "AttendanceCheckInCodes",
                column: "PublicId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AttendanceCheckInCodes_PublicId",
                table: "AttendanceCheckInCodes");

            migrationBuilder.DropColumn(
                name: "CheckInWindowMinutes",
                table: "AttendanceSettings");

            migrationBuilder.DropColumn(
                name: "CheckInIp",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "AttendanceCheckInCodes");
        }
    }
}
