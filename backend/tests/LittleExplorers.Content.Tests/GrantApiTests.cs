using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Content.Tests;

/// <summary>Staff grants and revokes (F06-R9, ADR-0009 section 5, F06 acceptance 7, slice S3).</summary>
public sealed class GrantApiTests
{
    private static string GrantUrl(Guid familyId) => $"/api/v1/billing/admin/families/{familyId}/grants";

    private static object Body(string reason = "Pilot school", string plan = "Premium", string source = "manual", DateTimeOffset? expiresAt = null) =>
        new { plan, source, expiresAt = expiresAt ?? DateTimeOffset.UtcNow.AddDays(30), reason };

    /// <summary>A real family account: grants for unknown families are refused.</summary>
    private static async Task<Guid> FamilyAsync(ContentApiFactory f)
    {
        var id = Guid.NewGuid();
        await f.ParentAsync($"family-{id:N}", id);
        return id;
    }

    private static async Task<(int Entitlements, int Audits)> CountsAsync(ContentApiFactory f)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingDb>();
        return (await db.Entitlements.CountAsync(), await db.EntitlementAudits.CountAsync());
    }

    private static async Task<Guid> IdOfAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task A_grant_with_a_reason_creates_the_entitlement_and_exactly_one_audit_row()
    {
        using var f = new ContentApiFactory();
        var family = await FamilyAsync(f);
        var admin = await f.AdminAsync();

        var response = await admin.PostAsJsonAsync(GrantUrl(family), Body());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal((1, 1), await CountsAsync(f));
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingDb>();
        var audit = await db.EntitlementAudits.SingleAsync();
        Assert.Equal(AuditActions.Granted, audit.Action);
        Assert.Equal(AuditActors.Staff, audit.ActorType);
        Assert.NotNull(audit.ActorUserId);
        Assert.Equal("Pilot school", audit.Reason);
        Assert.Equal(family, audit.FamilyId);
        Assert.True(await scope.ServiceProvider.GetRequiredService<IEntitlementReader>().HasPremiumAsync(family));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_grant_without_a_reason_is_rejected_and_writes_nothing(string reason)
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();

        var response = await admin.PostAsJsonAsync(GrantUrl(Guid.NewGuid()), Body(reason));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal((0, 0), await CountsAsync(f));
    }

    [Fact]
    public async Task A_missing_reason_property_and_a_too_long_reason_are_rejected()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();

        var missing = await admin.PostAsJsonAsync(GrantUrl(Guid.NewGuid()), new { plan = "Premium", source = "manual", expiresAt = DateTimeOffset.UtcNow.AddDays(1) });
        var tooLong = await admin.PostAsJsonAsync(GrantUrl(Guid.NewGuid()), Body(new string('x', 501)));
        var maxLength = await admin.PostAsJsonAsync(GrantUrl(await FamilyAsync(f)), Body(new string('x', 500)));

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.Created, maxLength.StatusCode);
        Assert.Equal((1, 1), await CountsAsync(f));
    }

    [Fact]
    public async Task A_manual_or_promo_grant_needs_a_future_expiry()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();

        var none = await admin.PostAsJsonAsync(GrantUrl(Guid.NewGuid()), new { plan = "Premium", source = "promo", reason = "x" });
        var past = await admin.PostAsJsonAsync(GrantUrl(Guid.NewGuid()), Body(expiresAt: DateTimeOffset.UtcNow.AddMinutes(-1)));

        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
        Assert.Equal((0, 0), await CountsAsync(f));
    }

    [Theory]
    [InlineData("Free", "manual")]
    [InlineData("Gold", "manual")]
    [InlineData("Premium", "web")]
    [InlineData("Premium", "apple")]
    public async Task Only_premium_or_family_and_only_manual_or_promo_are_accepted(string plan, string source)
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();

        var response = await admin.PostAsJsonAsync(GrantUrl(Guid.NewGuid()), Body(plan: plan, source: source));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal((0, 0), await CountsAsync(f));
    }

    [Fact]
    public async Task A_non_admin_gets_403_and_no_row_is_written()
    {
        using var f = new ContentApiFactory();
        var family = Guid.NewGuid();
        foreach (var client in new[] { await f.ParentAsync(), await f.StaffAsync("author", StaffRoles.Author), await f.StaffAsync("publisher", StaffRoles.Publisher) })
        {
            var response = await client.PostAsJsonAsync(GrantUrl(family), Body());
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        Assert.Equal((0, 0), await CountsAsync(f));
    }

    [Fact]
    public async Task An_unauthenticated_caller_gets_401_on_every_route()
    {
        using var f = new ContentApiFactory();
        var anonymous = f.CreateClient();
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(GrantUrl(id), Body())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync($"/api/v1/billing/admin/entitlements/{id}/revoke", new { reason = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync($"/api/v1/billing/admin/entitlements/{id}/expiry", new { expiresAt = DateTimeOffset.UtcNow.AddDays(1), reason = "x" })).StatusCode);
        Assert.Equal((0, 0), await CountsAsync(f));
    }

    [Fact]
    public async Task Revoke_writes_one_more_audit_row_and_keeps_the_earlier_one_unchanged()
    {
        using var f = new ContentApiFactory();
        var family = await FamilyAsync(f);
        var admin = await f.AdminAsync();
        var id = await IdOfAsync(await admin.PostAsJsonAsync(GrantUrl(family), Body()));

        var noReason = await admin.PostAsJsonAsync($"/api/v1/billing/admin/entitlements/{id}/revoke", new { reason = " " });
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        Assert.Equal((1, 1), await CountsAsync(f));

        var revoked = await admin.PostAsJsonAsync($"/api/v1/billing/admin/entitlements/{id}/revoke", new { reason = "Requested by the school" });
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        var again = await admin.PostAsJsonAsync($"/api/v1/billing/admin/entitlements/{id}/revoke", new { reason = "Again" });
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        Assert.Equal((1, 2), await CountsAsync(f));
        using var scope = f.Services.CreateScope();
        var audits = await scope.ServiceProvider.GetRequiredService<BillingDb>().EntitlementAudits.OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(new[] { AuditActions.Granted, AuditActions.Revoked }, audits.Select(a => a.Action).ToArray());
        Assert.Equal("Pilot school", audits[0].Reason);
        Assert.False(await scope.ServiceProvider.GetRequiredService<IEntitlementReader>().HasPremiumAsync(family));
    }

    [Fact]
    public async Task Revoking_an_unknown_entitlement_is_404_and_writes_nothing()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();

        var response = await admin.PostAsJsonAsync($"/api/v1/billing/admin/entitlements/{Guid.NewGuid()}/revoke", new { reason = "x" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal((0, 0), await CountsAsync(f));
    }

    [Fact]
    public async Task Changing_the_expiry_needs_a_reason_and_a_future_date_and_writes_one_audit_row()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var id = await IdOfAsync(await admin.PostAsJsonAsync(GrantUrl(await FamilyAsync(f)), Body()));
        var url = $"/api/v1/billing/admin/entitlements/{id}/expiry";
        var later = DateTimeOffset.UtcNow.AddDays(90);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(url, new { expiresAt = later, reason = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(url, new { reason = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(url, new { expiresAt = DateTimeOffset.UtcNow.AddDays(-1), reason = "x" })).StatusCode);
        Assert.Equal((1, 1), await CountsAsync(f));

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(url, new { expiresAt = later, reason = "Extended" })).StatusCode);

        Assert.Equal((1, 2), await CountsAsync(f));
        using var scope = f.Services.CreateScope();
        var last = await scope.ServiceProvider.GetRequiredService<BillingDb>().EntitlementAudits.OrderByDescending(a => a.Id).FirstAsync();
        Assert.Equal(AuditActions.ExpiryChanged, last.Action);
    }

    [Fact]
    public async Task A_non_admin_cannot_revoke_or_change_expiry()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var id = await IdOfAsync(await admin.PostAsJsonAsync(GrantUrl(await FamilyAsync(f)), Body()));
        var parent = await f.ParentAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await parent.PostAsJsonAsync($"/api/v1/billing/admin/entitlements/{id}/revoke", new { reason = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent.PutAsJsonAsync($"/api/v1/billing/admin/entitlements/{id}/expiry", new { expiresAt = DateTimeOffset.UtcNow.AddDays(5), reason = "x" })).StatusCode);
        Assert.Equal((1, 1), await CountsAsync(f));
    }

    [Fact]
    public async Task A_grant_for_an_unknown_family_is_404_and_writes_nothing()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();

        var response = await admin.PostAsJsonAsync(GrantUrl(Guid.NewGuid()), Body());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal((0, 0), await CountsAsync(f));
    }

    [Fact]
    public async Task An_expiry_beyond_the_five_year_cap_is_rejected_for_grants_and_for_changes()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var family = await FamilyAsync(f);

        var tooFar = await admin.PostAsJsonAsync(GrantUrl(family), Body(expiresAt: DateTimeOffset.UtcNow.AddYears(5).AddDays(2)));
        Assert.Equal(HttpStatusCode.BadRequest, tooFar.StatusCode);
        Assert.Equal((0, 0), await CountsAsync(f));

        var id = await IdOfAsync(await admin.PostAsJsonAsync(GrantUrl(family), Body(expiresAt: DateTimeOffset.UtcNow.AddYears(5).AddDays(-2))));
        var url = $"/api/v1/billing/admin/entitlements/{id}/expiry";
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(url, new { expiresAt = DateTimeOffset.UtcNow.AddYears(6), reason = "x" })).StatusCode);
        Assert.Equal((1, 1), await CountsAsync(f));
    }
}
