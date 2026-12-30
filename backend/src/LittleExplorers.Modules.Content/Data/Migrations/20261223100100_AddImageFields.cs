using System;
using LittleExplorers.Modules.Content.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LittleExplorers.Modules.Content.Data.Migrations
{
    /// <summary>
    /// ADR-0012 slice I2: optional hero image on questions and cover image on categories (ids in the Media module, deliberately no
    /// foreign key), plus per-language alt text and caption. All columns are nullable, so existing rows and releases stay valid.
    /// Hand-written (no .NET SDK was available), model snapshot updated to match.
    /// </summary>
    [DbContext(typeof(ContentDb))]
    [Migration("20261223100100_AddImageFields")]
    public partial class AddImageFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(name: "CoverMediaId", schema: "content", table: "category", type: "uuid", nullable: true);
            migrationBuilder.AddColumn<string>(name: "ImageAlt", schema: "content", table: "category_translation", type: "character varying(200)", maxLength: 200, nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "HeroMediaId", schema: "content", table: "question", type: "uuid", nullable: true);
            migrationBuilder.AddColumn<string>(name: "ImageAlt", schema: "content", table: "question_translation", type: "character varying(200)", maxLength: 200, nullable: true);
            migrationBuilder.AddColumn<string>(name: "ImageCaption", schema: "content", table: "question_translation", type: "character varying(300)", maxLength: 300, nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "CoverMediaId", schema: "content", table: "category");
            migrationBuilder.DropColumn(name: "ImageAlt", schema: "content", table: "category_translation");
            migrationBuilder.DropColumn(name: "HeroMediaId", schema: "content", table: "question");
            migrationBuilder.DropColumn(name: "ImageAlt", schema: "content", table: "question_translation");
            migrationBuilder.DropColumn(name: "ImageCaption", schema: "content", table: "question_translation");
        }
    }
}
