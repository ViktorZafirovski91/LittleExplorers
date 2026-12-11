using System;
using LittleExplorers.Modules.Content.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LittleExplorers.Modules.Content.Data.Migrations
{
    /// <summary>
    /// F02-R4 / ADR-0006, additive only: the glossary, the append-only acknowledgements of check findings, and the revision of the
    /// source text a translation was saved against. Hand-written (no .NET SDK was available), model snapshot updated to match.
    /// </summary>
    [DbContext(typeof(ContentDb))]
    [Migration("20261211090000_AddTranslationChecks")]
    public partial class AddTranslationChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Nullable on purpose: the source language text itself has no "source revision seen".
            migrationBuilder.AddColumn<int>(name: "SourceRevisionSeen", schema: "content", table: "question_translation", type: "integer", nullable: true);

            // Backfill: every existing translation is taken to match the source as it is now (no source_changed warnings on day one).
            // 'mk' is the source language (Content:SourceLanguage default); a different configured source needs the same statement.
            migrationBuilder.Sql("""
                UPDATE content.question_translation AS t
                SET "SourceRevisionSeen" = m."Revision"
                FROM content.question_translation AS m
                WHERE m."QuestionId" = t."QuestionId" AND m."Locale" = 'mk' AND t."Locale" <> 'mk';
                """);

            migrationBuilder.CreateTable(
                name: "glossary_term",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MkTerm = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MkTermKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EnAcceptedJson = table.Column<string>(type: "text", nullable: false),
                    MatchMode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_glossary_term", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "translation_check_ack",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TranslationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    FindingsFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_translation_check_ack", x => x.Id);
                    table.ForeignKey(
                        name: "FK_translation_check_ack_question_translation_TranslationId",
                        column: x => x.TranslationId,
                        principalSchema: "content",
                        principalTable: "question_translation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_glossary_term_MkTermKey",
                schema: "content",
                table: "glossary_term",
                column: "MkTermKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_translation_check_ack_TranslationId_Revision",
                schema: "content",
                table: "translation_check_ack",
                columns: new[] { "TranslationId", "Revision" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "translation_check_ack", schema: "content");
            migrationBuilder.DropTable(name: "glossary_term", schema: "content");
            migrationBuilder.DropColumn(name: "SourceRevisionSeen", schema: "content", table: "question_translation");
        }
    }
}
