using System.Text.Json;
using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Billing.Tests;

/// <summary>The reader and the audited writer on a real (SQLite) database. The PostgreSQL trigger is exercised by the CI migrations job only.</summary>
public sealed class EntitlementServiceTests
{
    private static readonly Guid Family = Guid.NewGuid();
    private static readonly Guid Staff = Guid.NewGuid();

    [Fact]
    public async Task A_family_with_no_row_is_free_and_not_premium()
    {
        using var t = new TestDb();
        await using var db = t.NewContext();
        Assert.False(await t.Reader(db).HasPremiumAsync(Family));
        Assert.Equal(EffectiveEntitlement.Free, await t.Reader(db).GetAsync(Family));
    }

    [Theory]
    [InlineData(EntitlementPlan.Premium)]
    [InlineData(EntitlementPlan.Family)]
    public async Task An_active_row_gives_premium_and_other_families_stay_free(EntitlementPlan plan)
    {
        using var t = new TestDb();
        await using var db = t.NewContext();
        await t.Changes(db).GrantAsync(Family, plan, EntitlementSource.Promo, t.Time.GetUtcNow().UtcDateTime.AddDays(30), Actor.Staff(Staff), "pilot");
        await using var read = t.NewContext();
        Assert.True(await t.Reader(read).HasPremiumAsync(Family));
        Assert.Equal(plan, (await t.Reader(read).GetAsync(Family)).Plan);
        Assert.False(await t.Reader(read).HasPremiumAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Expiry_is_read_from_the_injected_clock()
    {
        using var t = new TestDb();
        await using (var db = t.NewContext())
            await t.Changes(db).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Web, t.Time.GetUtcNow().UtcDateTime.AddDays(1), Actor.System);
        await using var read = t.NewContext();
        Assert.True(await t.Reader(read).HasPremiumAsync(Family));
        t.Time.Advance(TimeSpan.FromDays(1)); // exactly at expires_at
        await using var later = t.NewContext();
        Assert.False(await t.Reader(later).HasPremiumAsync(Family));
    }

    [Fact]
    public async Task A_revoked_row_no_longer_counts_and_two_sources_resolve_to_the_higher_plan()
    {
        using var t = new TestDb();
        var end = t.Time.GetUtcNow().UtcDateTime.AddDays(30);
        Guid premiumId;
        await using (var db = t.NewContext())
        {
            premiumId = (await t.Changes(db).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Web, end, Actor.System)).Id;
            await t.Changes(db).GrantAsync(Family, EntitlementPlan.Family, EntitlementSource.Manual, end, Actor.Staff(Staff), "family trial");
        }
        await using (var read = t.NewContext())
            Assert.Equal(EntitlementPlan.Family, (await t.Reader(read).GetAsync(Family)).Plan);
        await using (var db = t.NewContext())
            Assert.True(await t.Changes(db).RevokeAsync(premiumId, Actor.System));
        await using var after = t.NewContext();
        Assert.Equal(EntitlementPlan.Family, (await t.Reader(after).GetAsync(Family)).Plan); // the other source still counts
    }

    [Fact]
    public async Task The_reader_memoises_per_scope_only()
    {
        using var t = new TestDb();
        await using var db = t.NewContext();
        var reader = t.Reader(db);
        Assert.False(await reader.HasPremiumAsync(Family));
        await using (var writer = t.NewContext())
            await t.Changes(writer).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Web, null, Actor.System);
        Assert.False(await reader.HasPremiumAsync(Family)); // same scope: remembered
        Assert.True(await t.Reader(t.NewContext()).HasPremiumAsync(Family)); // next request sees it at once
    }

    [Fact]
    public async Task Grant_writes_the_row_and_one_audit_row_together()
    {
        using var t = new TestDb();
        var end = t.Time.GetUtcNow().UtcDateTime.AddDays(30);
        await using (var db = t.NewContext())
            await t.Changes(db).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, end, Actor.Staff(Staff), "  support case  ");
        await using var read = t.NewContext();
        var row = await read.Entitlements.SingleAsync();
        var audit = await read.EntitlementAudits.SingleAsync();
        Assert.Equal(row.Id, audit.EntitlementId);
        Assert.Equal(Family, audit.FamilyId);
        Assert.Equal(AuditActions.Granted, audit.Action);
        Assert.Equal(AuditActors.Staff, audit.ActorType);
        Assert.Equal(Staff, audit.ActorUserId);
        Assert.Equal("support case", audit.Reason);
        Assert.Null(audit.Before);
        using var after = JsonDocument.Parse(audit.After!);
        Assert.Equal(["expiresAt", "plan", "source", "startsAt", "status"], after.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal("premium", after.RootElement.GetProperty("plan").GetString());
        Assert.Equal(t.Time.GetUtcNow().UtcDateTime, audit.OccurredAt);
    }

    [Fact]
    public async Task Revoke_and_expiry_change_each_write_exactly_one_audit_row_and_repeats_write_none()
    {
        using var t = new TestDb();
        var end = t.Time.GetUtcNow().UtcDateTime.AddDays(30);
        Guid id;
        await using (var db = t.NewContext())
        {
            id = (await t.Changes(db).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, end, Actor.Staff(Staff), "grant")).Id;
            Assert.True(await t.Changes(db).SetExpiryAsync(id, end.AddDays(10), Actor.Staff(Staff), "extended"));
            Assert.False(await t.Changes(db).SetExpiryAsync(id, end.AddDays(10), Actor.Staff(Staff), "same again"));
            Assert.True(await t.Changes(db).RevokeAsync(id, Actor.Staff(Staff), "ended"));
            Assert.False(await t.Changes(db).RevokeAsync(id, Actor.Staff(Staff), "twice"));
            Assert.False(await t.Changes(db).RevokeAsync(Guid.NewGuid(), Actor.System));
        }
        await using var read = t.NewContext();
        var actions = await read.EntitlementAudits.OrderBy(a => a.Id).Select(a => a.Action).ToListAsync();
        Assert.Equal([AuditActions.Granted, AuditActions.ExpiryChanged, AuditActions.Revoked], actions);
        var row = await read.Entitlements.SingleAsync();
        Assert.Equal(EntitlementState.Revoked, row.Status);
        Assert.Equal(end.AddDays(10), row.ExpiresAt);
        Assert.Equal(2, row.RowVersion);
    }

    [Fact]
    public async Task A_staff_change_without_a_reason_is_refused_and_leaves_nothing_behind()
    {
        using var t = new TestDb();
        await using (var db = t.NewContext())
        {
            var changes = t.Changes(db);
            await Assert.ThrowsAsync<ArgumentException>(() => changes.GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Manual, null, Actor.Staff(Staff), "   "));
            await Assert.ThrowsAsync<ArgumentException>(() => changes.GrantAsync(Family, EntitlementPlan.Free, EntitlementSource.Manual, null, Actor.System));
        }
        await using var read = t.NewContext();
        Assert.Empty(read.Entitlements);
        Assert.Empty(read.EntitlementAudits);
    }

    [Fact]
    public async Task A_failed_save_rolls_back_row_and_audit_together()
    {
        using var t = new TestDb();
        await using (var db = t.NewContext())
            await t.Changes(db).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Web, null, Actor.System, providerReference: "ref-1");
        await using (var db = t.NewContext())
            // the same provider reference twice violates the unique index: the second row and its audit row must both be absent
            await Assert.ThrowsAsync<DbUpdateException>(() =>
                t.Changes(db).GrantAsync(Guid.NewGuid(), EntitlementPlan.Family, EntitlementSource.Web, null, Actor.System, providerReference: "ref-1"));
        await using var read = t.NewContext();
        Assert.Equal(1, await read.Entitlements.CountAsync());
        Assert.Equal(1, await read.EntitlementAudits.CountAsync());
    }

    [Fact]
    public async Task Audit_rows_hold_no_provider_reference()
    {
        using var t = new TestDb();
        await using (var db = t.NewContext())
            await t.Changes(db).GrantAsync(Family, EntitlementPlan.Premium, EntitlementSource.Web, null, Actor.System, providerReference: "secret-provider-id");
        await using var read = t.NewContext();
        var audit = await read.EntitlementAudits.SingleAsync();
        Assert.DoesNotContain("secret-provider-id", audit.After, StringComparison.Ordinal);
        Assert.Equal(AuditActors.System, audit.ActorType);
        Assert.Null(audit.ActorUserId);
    }
}
