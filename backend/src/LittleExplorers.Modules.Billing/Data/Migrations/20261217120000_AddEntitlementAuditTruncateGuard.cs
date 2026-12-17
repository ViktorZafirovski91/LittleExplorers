using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LittleExplorers.Modules.Billing.Data.Migrations
{
    /// <summary>
    /// Closes the TRUNCATE bypass of the append-only audit guard (F06 QA Q1): the row trigger of InitialBilling does not fire on TRUNCATE.
    /// PostgreSQL only; SQLite hosts get an empty migration.
    /// </summary>
    public partial class AddEntitlementAuditTruncateGuard : Migration
    {
        private const string Postgres = "Npgsql.EntityFrameworkCore.PostgreSQL";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider != Postgres) return;
            migrationBuilder.Sql("""
                CREATE FUNCTION billing.entitlement_audit_truncate_guard() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'entitlement_audit is append-only: the table cannot be truncated';
                END;
                $$ LANGUAGE plpgsql;
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER entitlement_audit_truncate_guard BEFORE TRUNCATE ON billing.entitlement_audit
                FOR EACH STATEMENT EXECUTE FUNCTION billing.entitlement_audit_truncate_guard();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider != Postgres) return;
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS entitlement_audit_truncate_guard ON billing.entitlement_audit;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS billing.entitlement_audit_truncate_guard();");
        }
    }
}
