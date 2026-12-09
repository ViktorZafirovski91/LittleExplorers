using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LittleExplorers.Modules.Content.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "content");

            migrationBuilder.CreateTable(
                name: "category",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_category", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "content_release",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    PayloadJson = table.Column<string>(type: "text", nullable: false),
                    Checksum = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedByName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_content_release", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "category_translation",
                schema: "content",
                columns: table => new
                {
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Locale = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_category_translation", x => new { x.CategoryId, x.Locale });
                    table.ForeignKey(
                        name: "FK_category_translation_category_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "content",
                        principalTable: "category",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "question",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tags = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    AgeBands = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    IsFree = table.Column<bool>(type: "boolean", nullable: false),
                    Archived = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_question", x => x.Id);
                    table.ForeignKey(
                        name: "FK_question_category_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "content",
                        principalTable: "category",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "question_translation",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Locale = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ShortAnswer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Level5To7 = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Level8To10 = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Level11To12 = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    LearningObjective = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    QuizJson = table.Column<string>(type: "text", nullable: false),
                    Method = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Engine = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    AuthorId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    CheckedById = table.Column<Guid>(type: "uuid", nullable: true),
                    CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ApprovedById = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_question_translation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_question_translation_question_QuestionId",
                        column: x => x.QuestionId,
                        principalSchema: "content",
                        principalTable: "question",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "source_reference",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Citation = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DateChecked = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_source_reference", x => x.Id);
                    table.ForeignKey(
                        name: "FK_source_reference_question_QuestionId",
                        column: x => x.QuestionId,
                        principalSchema: "content",
                        principalTable: "question",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "translation_revision",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TranslationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SnapshotJson = table.Column<string>(type: "text", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_translation_revision", x => x.Id);
                    table.ForeignKey(
                        name: "FK_translation_revision_question_translation_TranslationId",
                        column: x => x.TranslationId,
                        principalSchema: "content",
                        principalTable: "question_translation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_category_Slug",
                schema: "content",
                table: "category",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_content_release_Language_Version",
                schema: "content",
                table: "content_release",
                columns: new[] { "Language", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_question_CategoryId",
                schema: "content",
                table: "question",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_question_translation_QuestionId_Locale",
                schema: "content",
                table: "question_translation",
                columns: new[] { "QuestionId", "Locale" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_source_reference_QuestionId",
                schema: "content",
                table: "source_reference",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_translation_revision_TranslationId_Revision",
                schema: "content",
                table: "translation_revision",
                columns: new[] { "TranslationId", "Revision" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "category_translation",
                schema: "content");

            migrationBuilder.DropTable(
                name: "content_release",
                schema: "content");

            migrationBuilder.DropTable(
                name: "source_reference",
                schema: "content");

            migrationBuilder.DropTable(
                name: "translation_revision",
                schema: "content");

            migrationBuilder.DropTable(
                name: "question_translation",
                schema: "content");

            migrationBuilder.DropTable(
                name: "question",
                schema: "content");

            migrationBuilder.DropTable(
                name: "category",
                schema: "content");
        }
    }
}
