using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Count",
                table: "Notifications",
                type: "int",
                nullable: false,
                // One, not zero: every notice already in the table stands for one event, and a
                // sign-in row that read "0 عمليات دخول" would be worse than the noise it replaces.
                defaultValue: 1);

            migrationBuilder.Sql(
                "UPDATE Notifications SET [Count] = 1 WHERE [Count] = 0;"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Count",
                table: "Notifications");
        }
    }
}
