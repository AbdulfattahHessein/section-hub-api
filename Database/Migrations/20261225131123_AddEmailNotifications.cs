using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NotificationEmail",
                table: "UserNotificationSettings",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EmailNotificationsEnabled",
                table: "AttendanceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            // The channel was declared and left switched off because nothing delivered it. It
            // delivers now, so the rows still carrying that old default are turned on; a user
            // can switch it off again from their own settings.
            migrationBuilder.Sql(
                "UPDATE [UserNotificationSettings] SET [SendViaEmail] = 1 WHERE [SendViaEmail] = 0;"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NotificationEmail",
                table: "UserNotificationSettings");

            migrationBuilder.DropColumn(
                name: "EmailNotificationsEnabled",
                table: "AttendanceSettings");
        }
    }
}
