using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class RefineNotificationTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // NotificationType was rebuilt: the 1-10 range held dead values from
            // another codebase, so Login moved from 11 to 1.
            migrationBuilder.Sql("UPDATE [Notifications] SET [Type] = 1 WHERE [Type] = 11;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [Notifications] SET [Type] = 11 WHERE [Type] = 1;");
        }
    }
}
