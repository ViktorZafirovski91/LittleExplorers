using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LittleExplorers.Modules.Content.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddContentReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "content_report",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Locale = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    TranslationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevisionAtReport = table.Column<int>(type: "integer", nullable: false),
                    ReasonCode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Note = table.Column<string>(type: "character varying(280)", maxLength: 280, nullable: true),
                    ReportCount = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastReportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TriagedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    TriagedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResolvedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedByName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResolutionNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ResolutionRevision = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_content_report", x => x.Id);
                    table.ForeignKey(
                        name: "FK_content_report_question_QuestionId",
                        column: x => x.QuestionId,
                        principalSchema: "content",
                        principalTable: "question",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_content_report_question_translation_TranslationId",
                        column: x => x.TranslationId,
                        principalSchema: "content",
                        principalTable: "question_translation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "content_report_event",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_content_report_event", x => x.Id);
                    table.ForeignKey(
                        name: "FK_content_report_event_content_report_ReportId",
                        column: x => x.ReportId,
                        principalSchema: "content",
                        principalTable: "content_report",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_content_report_QuestionId_Locale_ReasonCode",
                schema: "content",
                table: "content_report",
                columns: new[] { "QuestionId", "Locale", "ReasonCode" },
                unique: true,
                filter: "\"Status\" = 'open' AND \"Note\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_content_report_Status_LastReportedAt",
                schema: "content",
                table: "content_report",
                columns: new[] { "Status", "LastReportedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_content_report_TranslationId",
                schema: "content",
                table: "content_report",
                column: "TranslationId");

            migrationBuilder.CreateIndex(
                name: "IX_content_report_event_ReportId",
                schema: "content",
                table: "content_report_event",
                column: "ReportId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "content_report_event",
                schema: "content");

            migrationBuilder.DropTable(
                name: "content_report",
                schema: "content");
        }
    }
}
