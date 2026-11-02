using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUserTypeNoneDefault : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // `None` is no longer a valid user type. Fail loudly instead of
            // silently leaving rows that the new enum cannot parse.
            migrationBuilder.Sql(
                """
                IF EXISTS (SELECT 1 FROM [Users] WHERE [UserType] = N'None')
                    THROW 50000, 'Users with UserType = ''None'' must be assigned a real type before this migration can run.', 1;
                """
            );

            // The AddUserTypeToUserTable migration created an auto-named
            // default of 'None'. EF does not track that constraint, so find and
            // drop it dynamically rather than relying on its generated name.
            migrationBuilder.Sql(
                """
                DECLARE @constraint sysname;
                DECLARE @sql nvarchar(max);

                SELECT @constraint = dc.name
                FROM sys.default_constraints AS dc
                INNER JOIN sys.columns AS c
                    ON c.object_id = dc.parent_object_id
                    AND c.column_id = dc.parent_column_id
                WHERE dc.parent_object_id = OBJECT_ID(N'[Users]')
                  AND c.name = N'UserType';

                IF @constraint IS NOT NULL
                BEGIN
                    SET @sql = N'ALTER TABLE [Users] DROP CONSTRAINT ' + QUOTENAME(@constraint);
                    EXEC sp_executesql @sql;
                END
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER TABLE [Users] ADD CONSTRAINT [DF_Users_UserType] DEFAULT N'None' FOR [UserType];"
            );
        }
    }
}
