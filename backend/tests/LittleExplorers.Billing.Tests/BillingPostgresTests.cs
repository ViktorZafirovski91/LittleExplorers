using System.Text.Json;
using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LittleExplorers.Billing.Tests;

/// <summary>
/// F06 entitlement core on real PostgreSQL 16 (ADR-0009): migrations, schema versus model, the append-only trigger, check constraints,
/// audit rows, expiry boundary and a concurrent revoke. Skipped unless LE_TEST_PG is set; CI without PostgreSQL stays green.
/// </summary>
public sealed class BillingPostgresTests : IDisposable
{
    private static readonly Guid Family = Guid.NewGuid();
    private static readonly Guid Staff = Guid.NewGuid();
    private readonly PgScratch _pg = PgScratch.Admin.Length == 0 ? null! : new PgScratch();
    private readonly FakeTime _time = new(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));

    public void Dispose() => _pg?.Dispose();

    private async Task<BillingDb> MigratedAsync()
    {
        var db = _pg.Billing();
        await db.Database.MigrateAsync();
        return db;
    }

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var c = new NpgsqlConnection(_pg.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }

    private async Task<int> ExecAsync(string sql)
    {
        await using var c = new NpgsqlConnection(_pg.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c);
        return await cmd.ExecuteNonQueryAsync();
    }

    [PgFact]
    public async Task Migrations_apply_and_the_database_matches_the_model_with_nothing_pending()
    {
        await using var db = await MigratedAsync();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(["20261211120000_InitialBilling", "20261217120000_AddEntitlementAuditTruncateGuard"], (await db.Database.GetAppliedMigrationsAsync()).ToArray());

        // The snapshot (what the migrations build) must equal the current model: the same check as `dotnet ef migrations has-pending-model-changes`.
        var snapshot = db.GetService<IMigrationsAssembly>().ModelSnapshot!.Model;
        if (snapshot is IMutableModel mutable) snapshot = mutable.FinalizeModel();
        snapshot = db.GetService<IModelRuntimeInitializer>().Initialize(snapshot);
        var differ = db.GetService<IMigrationsModelDiffer>();
        Assert.False(differ.HasDifferences(snapshot.GetRelationalModel(), db.GetService<IDesignTimeModel>().Model.GetRelationalModel()));

        // Real column types, not just the model's idea of them.
        Assert.Equal("jsonb", await ScalarAsync<string>("SELECT data_type FROM information_schema.columns WHERE table_schema='billing' AND table_name='entitlement_audit' AND column_name='After'"));
        Assert.Equal("jsonb", await ScalarAsync<string>("SELECT data_type FROM information_schema.columns WHERE table_schema='billing' AND table_name='entitlement_audit' AND column_name='Before'"));
        Assert.Equal("timestamp with time zone", await ScalarAsync<string>("SELECT data_type FROM information_schema.columns WHERE table_schema='billing' AND table_name='entitlement' AND column_name='ExpiresAt'"));
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM pg_trigger WHERE tgname='entitlement_audit_guard' AND NOT tgisinternal"));
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM pg_trigger WHERE tgname='entitlement_audit_truncate_guard' AND NOT tgisinternal"));
        Assert.Equal(0L, await ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE contype='f' AND connamespace='billing'::regnamespace")); // ADR-0001: no foreign keys
    }

    [PgFact]
    public async Task Down_then_Up_round_trips_and_removes_the_trigger_function()
    {
        await using var db = await MigratedAsync();
        await db.GetService<IMigrator>().MigrateAsync("0");
        Assert.Equal(0L, await ScalarAsync<long>("SELECT count(*) FROM pg_proc WHERE proname LIKE 'entitlement_audit%guard'"));
        Assert.Equal(0L, await ScalarAsync<long>("SELECT count(*) FROM information_schema.tables WHERE table_schema='billing' AND table_name IN ('entitlement','entitlement_audit')"));
        await db.Database.MigrateAsync();
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM pg_trigger WHERE tgname='entitlement_audit_guard' AND NOT tgisinternal"));
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM pg_trigger WHERE tgname='entitlement_audit_truncate_guard' AND NOT tgisinternal"));
    }

    [PgFact]
    public async Task The_audit_table_refuses_truncate()
    {
        await using var db = await MigratedAsync();
        await new EntitlementChanges(db, _time).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, _time.GetUtcNow().UtcDateTime.AddDays(5), Actor.Staff(Staff), "pilot");
        var ex = await Assert.ThrowsAsync<PostgresException>(() => ExecAsync("TRUNCATE billing.entitlement_audit"));
        Assert.Contains("append-only", ex.MessageText, StringComparison.Ordinal);
        Assert.Equal(1, await db.EntitlementAudits.CountAsync());
    }

    [PgFact]
    public async Task The_audit_table_refuses_update_and_delete_but_not_insert()
    {
        await using var db = await MigratedAsync();
        await new EntitlementChanges(db, _time).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, _time.GetUtcNow().UtcDateTime.AddDays(5), Actor.Staff(Staff), "pilot");
        var update = await Assert.ThrowsAsync<PostgresException>(() => ExecAsync("UPDATE billing.entitlement_audit SET \"Reason\" = 'tampered'"));
        Assert.Contains("append-only", update.MessageText, StringComparison.Ordinal);
        await Assert.ThrowsAsync<PostgresException>(() => ExecAsync("DELETE FROM billing.entitlement_audit"));
        Assert.Equal(1, await db.EntitlementAudits.CountAsync());
    }

    [PgFact]
    public async Task Check_constraints_refuse_unknown_plan_source_status_actor_and_action()
    {
        await using var db = await MigratedAsync();
        const string cols = "\"Id\",\"FamilyId\",\"Plan\",\"Source\",\"Status\",\"StartsAt\",\"CancelAtPeriodEnd\",\"CreatedAt\",\"UpdatedAt\",\"RowVersion\"";
        string Row(string plan, string source, string status) =>
            $"INSERT INTO billing.entitlement ({cols}) VALUES ('{Guid.NewGuid()}','{Family}','{plan}','{source}','{status}',now(),false,now(),now(),0)";
        Assert.Equal(1, await ExecAsync(Row("Premium", "web", "active")));
        foreach (var bad in new[] { Row("Free", "web", "active"), Row("Gold", "web", "active"), Row("Premium", "stripe", "active"), Row("Premium", "web", "paused"), Row("premium", "web", "active") })
            Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() => ExecAsync(bad))).SqlState);
        static string Audit(string actor, string action) =>
            $"INSERT INTO billing.entitlement_audit (\"EntitlementId\",\"FamilyId\",\"OccurredAt\",\"ActorType\",\"Action\") VALUES ('{Guid.NewGuid()}','{Guid.NewGuid()}',now(),'{actor}','{action}')";
        Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() => ExecAsync(Audit("bot", "granted")))).SqlState);
        Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() => ExecAsync(Audit("system", "deleted")))).SqlState);
    }

    [PgFact]
    public async Task The_provider_reference_is_unique_per_source_only_when_set()
    {
        await using var db = await MigratedAsync();
        var changes = new EntitlementChanges(db, _time);
        var end = _time.GetUtcNow().UtcDateTime.AddDays(5);
        await changes.GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Web, end, Actor.System, providerReference: "ref-1");
        await changes.GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Apple, end, Actor.System, providerReference: "ref-1"); // other source
        await changes.GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, end, Actor.Staff(Staff), "a"); // null reference, twice
        await changes.GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, end, Actor.Staff(Staff), "b");
        var dup = await Assert.ThrowsAsync<DbUpdateException>(() => changes.GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Web, end, Actor.System, providerReference: "ref-1"));
        Assert.Equal("23505", ((PostgresException)dup.InnerException!).SqlState);
    }

    [PgFact]
    public async Task Grant_expiry_change_and_revoke_each_write_one_audit_row_with_actor_reason_and_snapshots()
    {
        await using var db = await MigratedAsync();
        var changes = new EntitlementChanges(db, _time);
        var start = _time.GetUtcNow().UtcDateTime;
        var row = await changes.GrantAsync(Family, EntitlementPlan.Family, EntitlementSource.Promo, start.AddDays(10), Actor.Staff(Staff), "  school pilot  ", providerReference: "secret-ref");
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.True(await changes.SetExpiryAsync(row.Id, start.AddDays(20), Actor.Staff(Staff), "extended"));
        Assert.False(await changes.SetExpiryAsync(row.Id, start.AddDays(20), Actor.Staff(Staff), "no change")); // unchanged: nothing written
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.True(await changes.RevokeAsync(row.Id, Actor.Staff(Staff), "ended early"));
        Assert.False(await changes.RevokeAsync(row.Id, Actor.Staff(Staff), "again")); // already revoked: nothing written
        Assert.False(await changes.RevokeAsync(Guid.NewGuid(), Actor.Staff(Staff), "unknown"));

        await using var read = _pg.Billing();
        var audits = await read.EntitlementAudits.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
        Assert.Equal([AuditActions.Granted, AuditActions.ExpiryChanged, AuditActions.Revoked], audits.Select(a => a.Action).ToArray());
        Assert.All(audits, a => { Assert.Equal(AuditActors.Staff, a.ActorType); Assert.Equal(Staff, a.ActorUserId); Assert.Equal(Family, a.FamilyId); Assert.Equal(row.Id, a.EntitlementId); });
        Assert.Equal(["school pilot", "extended", "ended early"], audits.Select(a => a.Reason).ToArray());
        Assert.Null(audits[0].Before);
        Assert.NotNull(audits[0].After);
        using (var after = JsonDocument.Parse(audits[0].After!))
        {
            Assert.Equal("family", after.RootElement.GetProperty("plan").GetString());
            Assert.Equal("promo", after.RootElement.GetProperty("source").GetString());
            Assert.Equal("active", after.RootElement.GetProperty("status").GetString());
        }
        using (var exp0 = JsonDocument.Parse(audits[1].Before!))
        using (var exp1 = JsonDocument.Parse(audits[1].After!))
        {
            Assert.Equal(start.AddDays(10), exp0.RootElement.GetProperty("expiresAt").GetDateTime().ToUniversalTime());
            Assert.Equal(start.AddDays(20), exp1.RootElement.GetProperty("expiresAt").GetDateTime().ToUniversalTime());
        }
        using (var rev = JsonDocument.Parse(audits[2].After!)) Assert.Equal("revoked", rev.RootElement.GetProperty("status").GetString());
        Assert.All(audits, a => Assert.DoesNotContain("secret-ref", (a.Before ?? "") + a.After + a.Reason, StringComparison.Ordinal)); // no provider reference in the audit
        Assert.True(audits[0].OccurredAt < audits[1].OccurredAt && audits[1].OccurredAt < audits[2].OccurredAt);
        var stored = await read.Entitlements.AsNoTracking().SingleAsync();
        Assert.Equal((EntitlementState.Revoked, 2), (stored.Status, stored.RowVersion));
        Assert.Equal(DateTimeKind.Utc, stored.ExpiresAt!.Value.Kind);
    }

    [PgFact]
    public async Task A_staff_change_without_a_reason_or_with_a_too_long_one_writes_nothing()
    {
        await using var db = await MigratedAsync();
        var changes = new EntitlementChanges(db, _time);
        var end = _time.GetUtcNow().UtcDateTime.AddDays(1);
        await Assert.ThrowsAsync<ArgumentException>(() => changes.GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, end, Actor.Staff(Staff), "  "));
        await Assert.ThrowsAsync<ArgumentException>(() => changes.GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, end, Actor.Staff(Staff), new string('x', 501)));
        await Assert.ThrowsAsync<ArgumentException>(() => changes.GrantAsync(Family, EntitlementPlan.Free, EntitlementSource.Manual, end, Actor.System));
        await changes.GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, end, Actor.Staff(Staff), new string('x', 500)); // boundary: 500 accepted
        Assert.Equal((1, 1), (await db.Entitlements.CountAsync(), await db.EntitlementAudits.CountAsync()));
    }

    [PgFact]
    public async Task Expiry_is_exclusive_to_the_microsecond_and_evaluated_with_the_injected_clock()
    {
        await using var db = await MigratedAsync();
        var end = _time.GetUtcNow().UtcDateTime.AddDays(1);
        await new EntitlementChanges(db, _time).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Web, end, Actor.System);
        async Task<bool> PremiumAtAsync(DateTime at)
        {
            _time.Set(new DateTimeOffset(at, TimeSpan.Zero));
            await using var read = _pg.Billing();
            return await new EntitlementService(read, _time).HasPremiumAsync(Family);
        }
        Assert.True(await PremiumAtAsync(end.AddTicks(-10)));   // one microsecond before
        Assert.False(await PremiumAtAsync(end));                // exactly at expires_at
        Assert.False(await PremiumAtAsync(end.AddTicks(10)));
        // not yet started
        await new EntitlementChanges(db, _time).GrantAsync(Guid.NewGuid(), EntitlementPlan.Premium, EntitlementSource.Web, end.AddDays(9), Actor.System, startsAt: end.AddDays(2));
        await using var other = _pg.Billing();
        var future = await other.Entitlements.AsNoTracking().SingleAsync(e => e.StartsAt == end.AddDays(2));
        Assert.False(EntitlementResolver.IsEffective(future, end));
        Assert.True(EntitlementResolver.IsEffective(future, end.AddDays(2)));
    }

    [PgFact]
    public async Task Local_and_unspecified_times_are_stored_as_the_same_utc_instant()
    {
        await using var db = await MigratedAsync();
        var utc = new DateTime(2026, 12, 20, 8, 30, 0, DateTimeKind.Utc);
        var offset = new DateTimeOffset(2026, 12, 20, 10, 30, 0, TimeSpan.FromHours(2));
        var row = await new EntitlementChanges(db, _time).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Web, offset.UtcDateTime, Actor.System);
        await using var read = _pg.Billing();
        Assert.Equal(utc, (await read.Entitlements.AsNoTracking().SingleAsync(e => e.Id == row.Id)).ExpiresAt);
    }

    [PgFact]
    public async Task Two_staff_revoking_the_same_row_at_once_leave_exactly_one_revoked_audit_row()
    {
        await using var seed = await MigratedAsync();
        var row = await new EntitlementChanges(seed, _time).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, _time.GetUtcNow().UtcDateTime.AddDays(3), Actor.Staff(Staff), "pilot");
        {
            await using var a = _pg.Billing();
            await using var b = _pg.Billing();
            // Both load the active row before either saves (the worst interleaving), then save together.
            var rowA = await a.Entitlements.SingleAsync(e => e.Id == row.Id);
            var rowB = await b.Entitlements.SingleAsync(e => e.Id == row.Id);
            rowA.Status = EntitlementState.Revoked; rowA.RowVersion++;
            rowB.Status = EntitlementState.Revoked; rowB.RowVersion++;
            a.EntitlementAudits.Add(new EntitlementAudit { EntitlementId = row.Id, FamilyId = Family, OccurredAt = DateTime.UtcNow, ActorType = "staff", ActorUserId = Staff, Action = "revoked" });
            b.EntitlementAudits.Add(new EntitlementAudit { EntitlementId = row.Id, FamilyId = Family, OccurredAt = DateTime.UtcNow, ActorType = "staff", ActorUserId = Staff, Action = "revoked" });
            var results = await Task.WhenAll(Try(a.SaveChangesAsync()), Try(b.SaveChangesAsync()));
            Assert.Equal(1, results.Count(r => r is null));
            Assert.Single(results.Where(r => r is DbUpdateConcurrencyException));
        }
        await using var read = _pg.Billing();
        Assert.Equal(1, await read.EntitlementAudits.CountAsync(x => x.Action == AuditActions.Revoked)); // loser wrote neither row nor audit
    }

    private static async Task<Exception?> Try(Task t)
    {
        try { await t; return null; } catch (Exception e) { return e; }
    }
}
