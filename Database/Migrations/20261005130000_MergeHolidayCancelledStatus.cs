using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class MergeHolidayCancelledStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // CancelledDueToHoliday (4) no longer exists: fold historic rows into Cancelled (3).
            migrationBuilder.Sql("UPDATE ActualSectionSessions SET Status = 3 WHERE Status = 4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Lossy merge by design: the holiday distinction cannot be restored.
        }
    }
}
