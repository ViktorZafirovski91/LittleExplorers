using LittleExplorers.Modules.Content.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LittleExplorers.Modules.Content.Data.Migrations
{
    /// <summary>
    /// F02-R4 re-QA finding L4: parallel identical acknowledgements could write duplicate rows. Removes existing duplicates (keeps the
    /// oldest) and replaces the plain (TranslationId, Revision) index with a unique one that also covers the findings fingerprint (its
    /// leading columns serve the old lookups). Hand-written (no .NET SDK was available), model snapshot updated to match.
    /// </summary>
    [DbContext(typeof(ContentDb))]
    [Migration("20261215090000_AddTranslationCheckAckUniqueIndex")]
    public partial class AddTranslationCheckAckUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM content.translation_check_ack
                WHERE "Id" IN (
                    SELECT "Id" FROM (
                        SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "TranslationId", "Revision", "FindingsFingerprint" ORDER BY "At", "Id") AS rn
                        FROM content.translation_check_ack) AS d
                    WHERE d.rn > 1);
                """);

            migrationBuilder.DropIndex(name: "IX_translation_check_ack_TranslationId_Revision", schema: "content", table: "translation_check_ack");

            migrationBuilder.CreateIndex(
                name: "UX_translation_check_ack_revision_fingerprint",
                schema: "content",
                table: "translation_check_ack",
                columns: new[] { "TranslationId", "Revision", "FindingsFingerprint" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "UX_translation_check_ack_revision_fingerprint", schema: "content", table: "translation_check_ack");

            migrationBuilder.CreateIndex(
                name: "IX_translation_check_ack_TranslationId_Revision",
                schema: "content",
                table: "translation_check_ack",
                columns: new[] { "TranslationId", "Revision" });
        }
    }
}
