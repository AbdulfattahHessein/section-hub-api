using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class AddSectionSwaps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SwapProposals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SwapProposals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SwapProposals_CourseOfferings_CourseOfferingId",
                        column: x => x.CourseOfferingId,
                        principalTable: "CourseOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SwapProposalParticipants",
                columns: table => new
                {
                    ProposalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromSectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToSectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Response = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RespondedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SwapProposalParticipants", x => new { x.ProposalId, x.StudentId });
                    table.ForeignKey(
                        name: "FK_SwapProposalParticipants_Sections_FromSectionId",
                        column: x => x.FromSectionId,
                        principalTable: "Sections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SwapProposalParticipants_Sections_ToSectionId",
                        column: x => x.ToSectionId,
                        principalTable: "Sections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SwapProposalParticipants_SwapProposals_ProposalId",
                        column: x => x.ProposalId,
                        principalTable: "SwapProposals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SwapProposalParticipants_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SwapRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromSectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToSectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ProposalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SwapRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SwapRequests_CourseOfferings_CourseOfferingId",
                        column: x => x.CourseOfferingId,
                        principalTable: "CourseOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SwapRequests_Sections_FromSectionId",
                        column: x => x.FromSectionId,
                        principalTable: "Sections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SwapRequests_Sections_ToSectionId",
                        column: x => x.ToSectionId,
                        principalTable: "Sections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SwapRequests_SwapProposals_ProposalId",
                        column: x => x.ProposalId,
                        principalTable: "SwapProposals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SwapRequests_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SwapProposalParticipants_FromSectionId",
                table: "SwapProposalParticipants",
                column: "FromSectionId");

            migrationBuilder.CreateIndex(
                name: "IX_SwapProposalParticipants_StudentId",
                table: "SwapProposalParticipants",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_SwapProposalParticipants_ToSectionId",
                table: "SwapProposalParticipants",
                column: "ToSectionId");

            migrationBuilder.CreateIndex(
                name: "IX_SwapProposals_CourseOfferingId_Status",
                table: "SwapProposals",
                columns: new[] { "CourseOfferingId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SwapRequests_CourseOfferingId_Status_CreatedAt",
                table: "SwapRequests",
                columns: new[] { "CourseOfferingId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SwapRequests_FromSectionId",
                table: "SwapRequests",
                column: "FromSectionId");

            migrationBuilder.CreateIndex(
                name: "IX_SwapRequests_ProposalId",
                table: "SwapRequests",
                column: "ProposalId");

            migrationBuilder.CreateIndex(
                name: "IX_SwapRequests_ToSectionId",
                table: "SwapRequests",
                column: "ToSectionId");

            migrationBuilder.CreateIndex(
                name: "UX_SwapRequests_Student_Offering_Active",
                table: "SwapRequests",
                columns: new[] { "StudentId", "CourseOfferingId" },
                unique: true,
                filter: "[Status] IN ('Pending', 'InProposal')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SwapProposalParticipants");

            migrationBuilder.DropTable(
                name: "SwapRequests");

            migrationBuilder.DropTable(
                name: "SwapProposals");
        }
    }
}
