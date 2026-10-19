using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class MoveSectionNoticeToSections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SectionNotices_CurriculumWeeks_CurriculumWeekId",
                table: "SectionNotices");

            migrationBuilder.AlterColumn<Guid>(
                name: "CurriculumWeekId",
                table: "SectionNotices",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AddForeignKey(
                name: "FK_SectionNotices_CurriculumWeeks_CurriculumWeekId",
                table: "SectionNotices",
                column: "CurriculumWeekId",
                principalTable: "CurriculumWeeks",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SectionNotices_CurriculumWeeks_CurriculumWeekId",
                table: "SectionNotices");

            migrationBuilder.AlterColumn<Guid>(
                name: "CurriculumWeekId",
                table: "SectionNotices",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SectionNotices_CurriculumWeeks_CurriculumWeekId",
                table: "SectionNotices",
                column: "CurriculumWeekId",
                principalTable: "CurriculumWeeks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
