using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class AddCurriculumResourceUniqueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_CurriculumResources_CurriculumWeekId_Title",
                table: "CurriculumResources",
                columns: new[] { "CurriculumWeekId", "Title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumResources_CurriculumWeekId_Url",
                table: "CurriculumResources",
                columns: new[] { "CurriculumWeekId", "Url" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CurriculumResources_CurriculumWeekId_Title",
                table: "CurriculumResources");

            migrationBuilder.DropIndex(
                name: "IX_CurriculumResources_CurriculumWeekId_Url",
                table: "CurriculumResources");
        }
    }
}
