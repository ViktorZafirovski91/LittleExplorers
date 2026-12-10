using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LittleExplorers.Modules.Content.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReleaseCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Nullable on purpose: existing releases get their catalog computed (and signed) by the application on first read,
            // because building it needs the JSON rules and the signing key, which live in code, not in SQL.
            migrationBuilder.AddColumn<string>(name: "CatalogJson", schema: "content", table: "content_release", type: "text", nullable: true);
            migrationBuilder.AddColumn<string>(name: "CatalogChecksum", schema: "content", table: "content_release", type: "character varying(64)", maxLength: 64, nullable: true);
            migrationBuilder.AddColumn<string>(name: "CatalogSignature", schema: "content", table: "content_release", type: "character varying(128)", maxLength: 128, nullable: true);
            migrationBuilder.AddColumn<string>(name: "CatalogSignatureKeyId", schema: "content", table: "content_release", type: "character varying(32)", maxLength: 32, nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "CatalogJson", schema: "content", table: "content_release");
            migrationBuilder.DropColumn(name: "CatalogChecksum", schema: "content", table: "content_release");
            migrationBuilder.DropColumn(name: "CatalogSignature", schema: "content", table: "content_release");
            migrationBuilder.DropColumn(name: "CatalogSignatureKeyId", schema: "content", table: "content_release");
        }
    }
}
