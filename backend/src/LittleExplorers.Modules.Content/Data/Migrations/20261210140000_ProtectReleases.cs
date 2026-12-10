using LittleExplorers.Modules.Content.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LittleExplorers.Modules.Content.Data.Migrations
{
    /// <summary>
    /// Releases are immutable (ADR-0004), which until now only held because the API has no update or delete. This makes the
    /// database refuse both on PostgreSQL. The one allowed change is the write-once backfill of the catalog columns on releases
    /// published before the catalog existed (<c>ReleaseCatalog.EnsureAsync</c>): they may go from null to a value, nothing else.
    /// No model change, so the model snapshot stays as it is.
    /// </summary>
    [DbContext(typeof(ContentDb))]
    [Migration("20261210140000_ProtectReleases")]
    public partial class ProtectReleases : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL") return; // SQLite (tests) has no such guard
            migrationBuilder.Sql("""
                CREATE FUNCTION content.content_release_guard() RETURNS trigger AS $$
                BEGIN
                    IF TG_OP = 'DELETE' THEN
                        RAISE EXCEPTION 'content_release is immutable: rows cannot be deleted';
                    END IF;
                    IF NEW."Id" IS DISTINCT FROM OLD."Id"
                       OR NEW."Language" IS DISTINCT FROM OLD."Language"
                       OR NEW."Version" IS DISTINCT FROM OLD."Version"
                       OR NEW."PayloadJson" IS DISTINCT FROM OLD."PayloadJson"
                       OR NEW."Checksum" IS DISTINCT FROM OLD."Checksum"
                       OR NEW."Signature" IS DISTINCT FROM OLD."Signature"
                       OR NEW."SignatureKeyId" IS DISTINCT FROM OLD."SignatureKeyId"
                       OR NEW."CreatedBy" IS DISTINCT FROM OLD."CreatedBy"
                       OR NEW."CreatedByName" IS DISTINCT FROM OLD."CreatedByName"
                       OR NEW."CreatedAt" IS DISTINCT FROM OLD."CreatedAt"
                       OR (OLD."CatalogJson" IS NOT NULL AND NEW."CatalogJson" IS DISTINCT FROM OLD."CatalogJson")
                       OR (OLD."CatalogChecksum" IS NOT NULL AND NEW."CatalogChecksum" IS DISTINCT FROM OLD."CatalogChecksum")
                       OR (OLD."CatalogSignature" IS NOT NULL AND NEW."CatalogSignature" IS DISTINCT FROM OLD."CatalogSignature")
                       OR (OLD."CatalogSignatureKeyId" IS NOT NULL AND NEW."CatalogSignatureKeyId" IS DISTINCT FROM OLD."CatalogSignatureKeyId")
                    THEN
                        RAISE EXCEPTION 'content_release is immutable: only the catalog columns may be filled in once';
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER content_release_guard BEFORE UPDATE OR DELETE ON content.content_release
                FOR EACH ROW EXECUTE FUNCTION content.content_release_guard();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL") return;
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS content_release_guard ON content.content_release;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS content.content_release_guard();");
        }
    }
}
