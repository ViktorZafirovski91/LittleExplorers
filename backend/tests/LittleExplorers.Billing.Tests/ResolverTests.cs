using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.SharedKernel;

namespace LittleExplorers.Billing.Tests;

/// <summary>ADR-0009 section 2: the precedence table, pure (no database, no clock).</summary>
public sealed class ResolverTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Family = Guid.NewGuid();
    private static int _seq;

    private static Entitlement Row(
        EntitlementPlan plan = EntitlementPlan.Premium, EntitlementSource source = EntitlementSource.Web,
        EntitlementState status = EntitlementState.Active, int startsDays = -10, int? expiresDays = 10, bool cancel = false) => new()
    {
        // ordered ids so the last-resort tie-break is predictable
        Id = new Guid(Interlocked.Increment(ref _seq), 0, 0, new byte[8]),
        FamilyId = Family, Plan = plan, Source = source, Status = status,
        StartsAt = Now.AddDays(startsDays), ExpiresAt = expiresDays is { } d ? Now.AddDays(d) : null, CancelAtPeriodEnd = cancel,
    };

    [Fact]
    public void No_row_is_free()
    {
        var result = EntitlementResolver.Resolve([], Now);
        Assert.Equal(EntitlementPlan.Free, result.Plan);
        Assert.Equal(EffectiveEntitlement.StatusNone, result.Status);
        Assert.False(result.IsPremium);
        Assert.Null(result.Source);
    }

    [Theory]
    [InlineData(EntitlementPlan.Premium)]
    [InlineData(EntitlementPlan.Family)]
    public void An_active_row_gives_its_plan(EntitlementPlan plan)
    {
        var result = EntitlementResolver.Resolve([Row(plan, EntitlementSource.Promo)], Now);
        Assert.Equal(plan, result.Plan);
        Assert.Equal(EffectiveEntitlement.StatusActive, result.Status);
        Assert.Equal("promo", result.Source);
        Assert.True(result.IsPremium);
        Assert.Equal(new DateTimeOffset(Now.AddDays(10)), result.ExpiresAt);
    }

    [Fact]
    public void Expiry_is_exclusive_and_start_is_inclusive()
    {
        Assert.False(EntitlementResolver.Resolve([Row(expiresDays: 0)], Now).IsPremium); // now == expires_at: over
        Assert.True(EntitlementResolver.Resolve([Row(expiresDays: 0)], Now.AddTicks(-1)).IsPremium);
        Assert.True(EntitlementResolver.Resolve([Row(startsDays: 0)], Now).IsPremium); // now == starts_at: started
        Assert.False(EntitlementResolver.Resolve([Row(startsDays: 1)], Now).IsPremium); // not started yet
    }

    [Fact]
    public void Expired_and_revoked_rows_never_count()
    {
        var rows = new[] { Row(expiresDays: -1), Row(EntitlementPlan.Family, status: EntitlementState.Revoked) };
        Assert.Equal(EntitlementPlan.Free, EntitlementResolver.Resolve(rows, Now).Plan);
    }

    [Fact]
    public void No_end_date_stays_effective()
    {
        Assert.True(EntitlementResolver.Resolve([Row(expiresDays: null)], Now.AddYears(50)).IsPremium);
        Assert.Null(EntitlementResolver.Resolve([Row(expiresDays: null)], Now).ExpiresAt);
    }

    [Fact]
    public void A_row_cancelled_at_period_end_stays_effective_until_expiry_and_says_so()
    {
        var result = EntitlementResolver.Resolve([Row(cancel: true)], Now);
        Assert.True(result.IsPremium);
        Assert.True(result.CancelAtPeriodEnd);
        Assert.False(EntitlementResolver.Resolve([Row(cancel: true)], Now.AddDays(11)).IsPremium);
    }

    [Fact]
    public void The_highest_plan_wins_even_if_it_is_older_or_ends_sooner()
    {
        var family = Row(EntitlementPlan.Family, EntitlementSource.Manual, startsDays: -30, expiresDays: 1);
        var premium = Row(EntitlementPlan.Premium, EntitlementSource.Web, startsDays: -1, expiresDays: 300);
        Assert.Equal(EntitlementPlan.Family, EntitlementResolver.Resolve([premium, family], Now).Plan);
        Assert.Equal(EntitlementPlan.Family, EntitlementResolver.Resolve([family, premium], Now).Plan);
    }

    [Fact]
    public void An_expired_higher_plan_does_not_hide_a_lower_active_one()
    {
        var family = Row(EntitlementPlan.Family, expiresDays: -1);
        var premium = Row(EntitlementPlan.Premium);
        Assert.Equal(EntitlementPlan.Premium, EntitlementResolver.Resolve([family, premium], Now).Plan);
    }

    [Fact]
    public void Same_plan_the_later_expiry_wins_and_no_end_is_latest()
    {
        var soon = Row(source: EntitlementSource.Web, expiresDays: 5);
        var later = Row(source: EntitlementSource.Manual, expiresDays: 50);
        var never = Row(source: EntitlementSource.Promo, expiresDays: null);
        Assert.Equal("manual", EntitlementResolver.Resolve([soon, later], Now).Source);
        Assert.Equal("promo", EntitlementResolver.Resolve([soon, later, never], Now).Source);
    }

    [Fact]
    public void Same_plan_and_expiry_the_source_order_decides()
    {
        var order = new[] { EntitlementSource.Web, EntitlementSource.Apple, EntitlementSource.Google, EntitlementSource.School, EntitlementSource.Promo, EntitlementSource.Manual };
        for (var i = 0; i < order.Length - 1; i++)
        {
            var rows = new[] { Row(source: order[i + 1]), Row(source: order[i]) };
            Assert.Equal(order[i].ToString().ToLowerInvariant(), EntitlementResolver.Resolve(rows, Now).Source);
        }
    }

    [Fact]
    public void Identical_rows_resolve_the_same_way_in_any_order()
    {
        var a = Row();
        var b = Row();
        Assert.Equal(EntitlementResolver.Winner([a, b], Now)!.Id, EntitlementResolver.Winner([b, a], Now)!.Id);
    }
}
