using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class AddUserTypeToUserTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UserType",
                table: "Users",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            // Backfill from the legacy role capabilities BEFORE dropping them.
            // Priority for multi-role users: Student > TeachingAssistant > Professor > None.
            migrationBuilder.Sql(
                """
                UPDATE [Users]
                SET [UserType] = CASE
                    WHEN EXISTS (
                        SELECT 1 FROM [UserRoles] [ur]
                        INNER JOIN [Roles] [r] ON [r].[Id] = [ur].[RoleId]
                        WHERE [ur].[UserId] = [Users].[Id] AND [r].[CanEnroll] = 1
                    ) THEN 'Student'
                    WHEN EXISTS (
                        SELECT 1 FROM [UserRoles] [ur]
                        INNER JOIN [Roles] [r] ON [r].[Id] = [ur].[RoleId]
                        WHERE [ur].[UserId] = [Users].[Id] AND [r].[CanTeach] = 1
                    ) THEN 'TeachingAssistant'
                    WHEN EXISTS (
                        SELECT 1 FROM [UserRoles] [ur]
                        INNER JOIN [Roles] [r] ON [r].[Id] = [ur].[RoleId]
                        WHERE [ur].[UserId] = [Users].[Id] AND [r].[CanLead] = 1
                    ) THEN 'Professor'
                    ELSE 'None'
                END;
                """);

            // Safety net for rows inserted without a type (e.g. migration already
            // applied with the empty-string default on another database).
            migrationBuilder.Sql(
                "UPDATE [Users] SET [UserType] = 'None' WHERE [UserType] IS NULL OR [UserType] = '';");

            migrationBuilder.AlterColumn<string>(
                name: "UserType",
                table: "Users",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.DropColumn(
                name: "CanEnroll",
                table: "Roles");

            migrationBuilder.DropColumn(
                name: "CanLead",
                table: "Roles");

            migrationBuilder.DropColumn(
                name: "CanTeach",
                table: "Roles");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UserType",
                table: "Users");

            migrationBuilder.AddColumn<bool>(
                name: "CanEnroll",
                table: "Roles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanLead",
                table: "Roles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanTeach",
                table: "Roles",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }
    }
}
