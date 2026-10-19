using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class MoveOutboxToDatabase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No schema change. OutboxMessage moved out of Domain.Modules.Notifications
            // into Database.Outbox — it was never a domain concept — so this migration
            // only re-records the entity's identity in the model snapshot. Table, index
            // and columns are untouched.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
