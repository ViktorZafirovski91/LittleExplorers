using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LittleExplorers.Modules.Learning.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialLearning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "learning");

            migrationBuilder.CreateTable(
                name: "favorite",
                schema: "learning",
                columns: table => new
                {
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    AddedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_favorite", x => new { x.ProfileId, x.QuestionId });
                });

            migrationBuilder.CreateTable(
                name: "progress_event",
                schema: "learning",
                columns: table => new
                {
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FromQuestionId = table.Column<Guid>(type: "uuid", nullable: true),
                    Correct = table.Column<int>(type: "integer", nullable: true),
                    Total = table.Column<int>(type: "integer", nullable: true),
                    MeaningfullyViewed = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_progress_event", x => new { x.ProfileId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "question_progress",
                schema: "learning",
                columns: table => new
                {
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    FirstOpenedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastOpenedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OpenCount = table.Column<int>(type: "integer", nullable: false),
                    MeaningfullyViewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    BestCorrect = table.Column<int>(type: "integer", nullable: true),
                    LatestCorrect = table.Column<int>(type: "integer", nullable: true),
                    LatestQuizAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    QuizTotal = table.Column<int>(type: "integer", nullable: true),
                    QuizAttempts = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_question_progress", x => new { x.ProfileId, x.QuestionId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_progress_event_ReceivedAt",
                schema: "learning",
                table: "progress_event",
                column: "ReceivedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "favorite", schema: "learning");
            migrationBuilder.DropTable(name: "progress_event", schema: "learning");
            migrationBuilder.DropTable(name: "question_progress", schema: "learning");
        }
    }
}
