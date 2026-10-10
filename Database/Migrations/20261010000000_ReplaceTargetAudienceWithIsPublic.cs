using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceTargetAudienceWithIsPublic : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPublic",
                table: "CurriculumResources",
                type: "bit",
                nullable: false,
                defaultValue: true);

            // Backfill from the legacy TargetAudience BEFORE dropping it.
            migrationBuilder.Sql(
                "UPDATE [CurriculumResources] SET [IsPublic] = CASE WHEN [TargetAudience] = 'All' THEN 1 ELSE 0 END;");

            migrationBuilder.DropColumn(name: "TargetAudience", table: "CurriculumResources");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TargetAudience",
                table: "CurriculumResources",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "All");

            migrationBuilder.Sql(
                "UPDATE [CurriculumResources] SET [TargetAudience] = CASE WHEN [IsPublic] = 1 THEN 'All' ELSE 'InstructorsOnly' END;");

            migrationBuilder.DropColumn(name: "IsPublic", table: "CurriculumResources");
        }
    }
}
