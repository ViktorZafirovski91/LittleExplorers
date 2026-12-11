using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LittleExplorers.Modules.Billing.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "billing");

            migrationBuilder.CreateTable(
                name: "entitlement",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Plan = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    StartsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ProviderReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelAtPeriodEnd = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RowVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_entitlement", x => x.Id);
                    table.CheckConstraint("CK_entitlement_plan", "\"Plan\" IN ('Premium', 'Family')");
                    table.CheckConstraint("CK_entitlement_source", "\"Source\" IN ('web', 'apple', 'google', 'school', 'promo', 'manual')");
                    table.CheckConstraint("CK_entitlement_status", "\"Status\" IN ('active', 'revoked')");
                });

            migrationBuilder.CreateTable(
                name: "entitlement_audit",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EntitlementId = table.Column<Guid>(type: "uuid", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ActorType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Before = table.Column<string>(type: "jsonb", nullable: true),
                    After = table.Column<string>(type: "jsonb", nullable: true),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_entitlement_audit", x => x.Id);
                    table.CheckConstraint("CK_entitlement_audit_action", "\"Action\" IN ('granted', 'revoked', 'expiry_changed', 'plan_changed', 'status_changed')");
                    table.CheckConstraint("CK_entitlement_audit_actor_type", "\"ActorType\" IN ('staff', 'system')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_entitlement_FamilyId",
                schema: "billing",
                table: "entitlement",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_entitlement_Source_ProviderReference",
                schema: "billing",
                table: "entitlement",
                columns: new[] { "Source", "ProviderReference" },
                unique: true,
                filter: "\"ProviderReference\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_entitlement_audit_FamilyId_OccurredAt",
                schema: "billing",
                table: "entitlement_audit",
                columns: new[] { "FamilyId", "OccurredAt" });

            // Append-only audit (ADR-0009 section 1): the database refuses UPDATE and DELETE. PostgreSQL only; SQLite (tests) has no such guard.
            if (ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL") return;
            migrationBuilder.Sql("""
                CREATE FUNCTION billing.entitlement_audit_guard() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'entitlement_audit is append-only: rows cannot be updated or deleted';
                END;
                $$ LANGUAGE plpgsql;
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER entitlement_audit_guard BEFORE UPDATE OR DELETE ON billing.entitlement_audit
                FOR EACH ROW EXECUTE FUNCTION billing.entitlement_audit_guard();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                migrationBuilder.Sql("DROP TRIGGER IF EXISTS entitlement_audit_guard ON billing.entitlement_audit;");
                migrationBuilder.Sql("DROP FUNCTION IF EXISTS billing.entitlement_audit_guard();");
            }
            migrationBuilder.DropTable(name: "entitlement", schema: "billing");
            migrationBuilder.DropTable(name: "entitlement_audit", schema: "billing");
        }
    }
}
