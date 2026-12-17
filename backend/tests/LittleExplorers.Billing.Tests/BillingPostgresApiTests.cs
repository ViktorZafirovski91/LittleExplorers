using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Billing.Tests;

/// <summary>
/// F06-R1, R2, R8, R9 through the real host on real PostgreSQL 16 (Identity, Content and Billing migrated): staff grants, permissions,
/// plan-based profile limit under concurrency, and the Content premium gate reading the real Billing database.
/// Skipped unless LE_TEST_PG is set.
/// </summary>
public sealed class BillingPostgresApiTests : IDisposable
{
    private const string Base = "/api/v1";
    private readonly PgHostFactory _f = PgScratch.Admin.Length == 0 ? null! : new PgHostFactory();

    public void Dispose() => _f?.Dispose();

    private static string GrantUrl(Guid family) => $"{Base}/billing/admin/families/{family}/grants";

    private static object Grant(DateTimeOffset? expires = null, string plan = "Premium", string? reason = "Pilot school") =>
        new { plan, source = "manual", expiresAt = expires ?? DateTimeOffset.UtcNow.AddDays(30), reason };

    private async Task<(int Rows, int Audits)> CountsAsync()
    {
        using var scope = _f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingDb>();
        return (await db.Entitlements.CountAsync(), await db.EntitlementAudits.CountAsync());
    }

    private async Task<List<EntitlementAudit>> AuditsAsync(Guid family)
    {
        using var scope = _f.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<BillingDb>().EntitlementAudits.AsNoTracking().Where(a => a.FamilyId == family).OrderBy(a => a.Id).ToListAsync();
    }

    private static async Task<Guid> IdOfAsync(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

    [PgFact]
    public async Task Admin_grant_revoke_and_expiry_change_work_end_to_end_with_one_audit_row_each()
    {
        var (parent, family) = await _f.ParentAsync();
        var admin = await _f.AdminAsync();
        Assert.Equal("free", (await parent.GetFromJsonAsync<JsonElement>($"{Base}/billing/entitlement")).GetProperty("plan").GetString());

        var created = await admin.PostAsJsonAsync(GrantUrl(family), Grant(plan: "Family"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = await IdOfAsync(created);
        var mine = await parent.GetFromJsonAsync<JsonElement>($"{Base}/billing/entitlement");
        Assert.Equal(("family", "manual", 4), (mine.GetProperty("plan").GetString(), mine.GetProperty("source").GetString(), mine.GetProperty("maxProfiles").GetInt32()));

        var newEnd = DateTimeOffset.UtcNow.AddDays(60);
        var put = await admin.PutAsJsonAsync($"{Base}/billing/admin/entitlements/{id}/expiry", new { expiresAt = newEnd, reason = "extended" });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.True(JsonDocument.Parse(await put.Content.ReadAsStringAsync()).RootElement.GetProperty("changed").GetBoolean());

        var revoke = await admin.PostAsJsonAsync($"{Base}/billing/admin/entitlements/{id}/revoke", new { reason = "ended" });
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        Assert.Equal("free", (await parent.GetFromJsonAsync<JsonElement>($"{Base}/billing/entitlement")).GetProperty("plan").GetString());
        // revoking again changes nothing and writes no audit row
        var again = await admin.PostAsJsonAsync($"{Base}/billing/admin/entitlements/{id}/revoke", new { reason = "twice" });
        Assert.False(JsonDocument.Parse(await again.Content.ReadAsStringAsync()).RootElement.GetProperty("changed").GetBoolean());

        var audits = await AuditsAsync(family);
        Assert.Equal([AuditActions.Granted, AuditActions.ExpiryChanged, AuditActions.Revoked], audits.Select(a => a.Action).ToArray());
        Assert.All(audits, a => { Assert.Equal(AuditActors.Staff, a.ActorType); Assert.NotNull(a.ActorUserId); });
        Assert.Equal(["Pilot school", "extended", "ended"], audits.Select(a => a.Reason).ToArray());
    }

    [PgFact]
    public async Task Only_an_admin_may_use_the_grant_endpoints_and_a_refusal_writes_nothing()
    {
        var (parent, family) = await _f.ParentAsync();
        var admin = await _f.AdminAsync();
        var id = await IdOfAsync(await admin.PostAsJsonAsync(GrantUrl(family), Grant()));
        var before = await CountsAsync();
        var clients = new List<(string Who, HttpClient Client, HttpStatusCode Expected)> { ("parent", parent, HttpStatusCode.Forbidden), ("anonymous", _f.CreateClient(), HttpStatusCode.Unauthorized) };
        foreach (var role in new[] { StaffRoles.Author, StaffRoles.Reviewer, StaffRoles.Publisher })
            clients.Add((role, await _f.StaffAsync(role.ToLowerInvariant(), role), HttpStatusCode.Forbidden));
        foreach (var (who, client, expected) in clients)
        {
            Assert.Equal(expected, (await client.PostAsJsonAsync(GrantUrl(family), Grant())).StatusCode);
            Assert.Equal(expected, (await client.PostAsJsonAsync($"{Base}/billing/admin/entitlements/{id}/revoke", new { reason = who })).StatusCode);
            Assert.Equal(expected, (await client.PutAsJsonAsync($"{Base}/billing/admin/entitlements/{id}/expiry", new { expiresAt = DateTimeOffset.UtcNow.AddDays(3), reason = who })).StatusCode);
        }
        Assert.Equal(before, await CountsAsync());
    }

    [PgFact]
    public async Task Unknown_family_and_unknown_entitlement_are_404_and_invalid_input_is_400_with_nothing_written()
    {
        var (_, family) = await _f.ParentAsync();
        var admin = await _f.AdminAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync(GrantUrl(Guid.NewGuid()), Grant())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync($"{Base}/billing/admin/entitlements/{Guid.NewGuid()}/revoke", new { reason = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{Base}/billing/admin/entitlements/{Guid.NewGuid()}/expiry", new { expiresAt = DateTimeOffset.UtcNow.AddDays(1), reason = "x" })).StatusCode);
        var bad = new[]
        {
            Grant(reason: null), Grant(reason: "   "), Grant(reason: new string('x', 501)), Grant(plan: "Free"), Grant(plan: "Gold"),
            Grant(DateTimeOffset.UtcNow.AddMinutes(-1)), Grant(DateTimeOffset.UtcNow.AddYears(5).AddDays(2)),
            new { plan = "Premium", source = "web", expiresAt = (DateTimeOffset?)DateTimeOffset.UtcNow.AddDays(3), reason = "provider source is not a staff grant" },
            new { plan = "Premium", source = "manual", expiresAt = (DateTimeOffset?)null, reason = "no end" },
        };
        foreach (var body in bad) Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(GrantUrl(family), body)).StatusCode);
        Assert.Equal((0, 0), await CountsAsync());
        // boundaries accepted: 500-character reason, expiry just inside 5 years
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(GrantUrl(family), Grant(DateTimeOffset.UtcNow.AddYears(5).AddDays(-1), reason: new string('x', 500)))).StatusCode);
    }

    [PgFact]
    public async Task A_grant_that_expires_stops_opening_the_premium_gate_and_limits_with_no_other_change()
    {
        var (parent, family) = await _f.ParentAsync();
        using (var scope = _f.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EntitlementChanges>().GrantAsync(family, EntitlementPlan.Family, EntitlementSource.Web, DateTime.UtcNow.AddSeconds(3), Actor.System);
        Assert.Equal("family", (await parent.GetFromJsonAsync<JsonElement>($"{Base}/billing/entitlement")).GetProperty("plan").GetString());
        await Task.Delay(TimeSpan.FromSeconds(3.5));
        var after = await parent.GetFromJsonAsync<JsonElement>($"{Base}/billing/entitlement");
        Assert.Equal(("free", 1), (after.GetProperty("plan").GetString(), after.GetProperty("maxProfiles").GetInt32()));
    }

    private static object Profile(int i) => new { displayName = $"Kid{i}", avatar = "fox", ageBand = "5-7", appLanguage = "mk", learningLanguage = "en" };

    private static async Task<HttpStatusCode[]> CreateInParallelAsync(HttpClient client, int count, int offset = 0) =>
        await Task.WhenAll(Enumerable.Range(offset, count).Select(async i => (await client.PostAsJsonAsync($"{Base}/profiles", Profile(i))).StatusCode));

    private async Task<int> ProfileCountAsync(Guid family)
    {
        using var scope = _f.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<LittleExplorers.Modules.Identity.Data.IdentityDb>().ChildProfiles.CountAsync(p => p.FamilyId == family);
    }

    [PgFact]
    public async Task Parallel_profile_creates_never_exceed_the_plan_limit_on_postgres()
    {
        // Free (limit 1) and Family (limit 4), repeated: the family-row concurrency stamp must serialise the creates.
        for (var round = 0; round < 5; round++)
        {
            var (free, freeFamily) = await _f.ParentAsync();
            var freeResults = await CreateInParallelAsync(free, 10);
            Assert.Equal(1, await ProfileCountAsync(freeFamily));
            Assert.Equal(1, freeResults.Count(s => s == HttpStatusCode.Created));
            Assert.All(freeResults, s => Assert.True(s is HttpStatusCode.Created or HttpStatusCode.Conflict, s.ToString())); // never a 500

            var (plus, plusFamily) = await _f.ParentAsync();
            using (var scope = _f.Services.CreateScope())
                await scope.ServiceProvider.GetRequiredService<EntitlementChanges>().GrantAsync(plusFamily, EntitlementPlan.Family, EntitlementSource.Web, null, Actor.System);
            var plusResults = await CreateInParallelAsync(plus, 12);
            Assert.True(await ProfileCountAsync(plusFamily) <= 4);
            Assert.Equal(await ProfileCountAsync(plusFamily), plusResults.Count(s => s == HttpStatusCode.Created));
            Assert.All(plusResults, s => Assert.True(s is HttpStatusCode.Created or HttpStatusCode.Conflict, s.ToString()));
            // after the burst the family can still fill up to the limit sequentially
            for (var i = 100; i < 104; i++) await plus.PostAsJsonAsync($"{Base}/profiles", Profile(i));
            Assert.Equal(4, await ProfileCountAsync(plusFamily));
            Assert.Equal(HttpStatusCode.Conflict, (await plus.PostAsJsonAsync($"{Base}/profiles", Profile(999))).StatusCode);
        }
    }

    // ---- premium gate with the real Billing database (F04-R9 reading F06-R1) ----

    private static async Task PublishOnePremiumQuestionAsync(HttpClient admin)
    {
        var cat = await admin.PostAsJsonAsync($"{Base}/cms/categories", new { slug = "space", sortOrder = 1 });
        cat.EnsureSuccessStatusCode();
        var categoryId = await IdOfAsync(cat);
        var q = await admin.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId, tags = new[] { "sky" }, ageBands = new[] { "5-7" }, isFree = false });
        q.EnsureSuccessStatusCode();
        var id = await IdOfAsync(q);
        (await admin.PostAsJsonAsync($"{Base}/cms/questions/{id}/sources", new { citation = "src", url = "https://example.org/x", dateChecked = "2026-12-01" })).EnsureSuccessStatusCode();
        var body = new
        {
            title = "Naslov", shortAnswer = "PREMIUM-TEXT", level5To7 = "L1", level8To10 = "L2", level11To12 = "L3", learningObjective = "Goal", method = "original", engine = (string?)null,
            quiz = new[] { new { kind = "true_false", prompt = "Q", options = new[] { "Yes", "No" }, correctIndex = 0 } },
        };
        (await admin.PutAsJsonAsync($"{Base}/cms/questions/{id}/translations/mk", body)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"{Base}/cms/questions/{id}/translations/mk/check", null)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"{Base}/cms/questions/{id}/translations/mk/approve", null)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
    }

    [PgFact]
    public async Task The_full_release_follows_the_real_billing_rows_grant_opens_revoke_closes_and_other_families_stay_out()
    {
        var admin = await _f.AdminAsync();
        await PublishOnePremiumQuestionAsync(admin);
        var (parent, family) = await _f.ParentAsync();
        var (other, _) = await _f.ParentAsync();
        const string Url = $"{Base}/content/releases/mk/latest/full";

        Assert.Equal(HttpStatusCode.Unauthorized, (await _f.CreateClient().GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent.GetAsync(Url)).StatusCode);

        var id = await IdOfAsync(await admin.PostAsJsonAsync(GrantUrl(family), Grant()));
        var open = await parent.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        Assert.Contains("PREMIUM-TEXT", await open.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(Url)).StatusCode);
        Assert.DoesNotContain("PREMIUM-TEXT", await (await _f.CreateClient().GetAsync($"{Base}/content/releases/mk/latest")).Content.ReadAsStringAsync(), StringComparison.Ordinal);

        (await admin.PostAsJsonAsync($"{Base}/billing/admin/entitlements/{id}/revoke", new { reason = "ended" })).EnsureSuccessStatusCode();
        var closed = await parent.GetAsync(Url);
        Assert.Equal(HttpStatusCode.Forbidden, closed.StatusCode);
        Assert.DoesNotContain("PREMIUM-TEXT", await closed.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        // an expired row closes the gate as well (expiry is evaluated at read time, no job needed)
        using (var scope = _f.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EntitlementChanges>().GrantAsync(family, EntitlementPlan.Premium, EntitlementSource.Web, DateTime.UtcNow.AddSeconds(2), Actor.System);
        Assert.Equal(HttpStatusCode.OK, (await parent.GetAsync(Url)).StatusCode);
        await Task.Delay(TimeSpan.FromSeconds(2.5));
        Assert.Equal(HttpStatusCode.Forbidden, (await parent.GetAsync(Url)).StatusCode);
    }
}
