using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LittleExplorers.SharedKernel;

namespace LittleExplorers.Billing.Tests;

/// <summary>F06-R1/R8 through the real host (ADR-0009 sections 4 and 5, plan S2): limits come from the entitlement, not from config.</summary>
public sealed class EntitlementApiTests : IClassFixture<BillingApiFactory>
{
    private readonly BillingApiFactory _factory;

    public EntitlementApiTests(BillingApiFactory factory) => _factory = factory;

    private static async Task<HttpStatusCode> CreateProfileAsync(HttpClient client, string name) =>
        (await client.PostAsJsonAsync("/api/v1/profiles", BillingApiFactory.Profile(name))).StatusCode;

    [Fact]
    public async Task A_free_family_gets_one_profile_and_the_second_is_refused()
    {
        var (client, _) = await _factory.SignedInParentAsync();
        Assert.Equal(HttpStatusCode.Created, await CreateProfileAsync(client, "One"));
        Assert.Equal(HttpStatusCode.Conflict, await CreateProfileAsync(client, "Two"));
    }

    [Fact]
    public async Task A_family_plan_allows_four_profiles_and_refuses_the_fifth()
    {
        var (client, familyId) = await _factory.SignedInParentAsync();
        await _factory.GivePlanAsync(familyId, EntitlementPlan.Family);
        for (var i = 1; i <= 4; i++) Assert.Equal(HttpStatusCode.Created, await CreateProfileAsync(client, $"Kid{i}"));
        Assert.Equal(HttpStatusCode.Conflict, await CreateProfileAsync(client, "Kid5"));
    }

    [Fact]
    public async Task The_limit_follows_the_entitlement_with_no_other_change()
    {
        var (client, familyId) = await _factory.SignedInParentAsync();
        Assert.Equal(HttpStatusCode.Created, await CreateProfileAsync(client, "One"));
        Assert.Equal(HttpStatusCode.Conflict, await CreateProfileAsync(client, "Two"));
        await _factory.GivePlanAsync(familyId, EntitlementPlan.Family);
        Assert.Equal(HttpStatusCode.Created, await CreateProfileAsync(client, "Two"));
    }

    [Fact]
    public async Task The_entitlement_endpoint_shows_the_own_family_without_provider_details()
    {
        var (client, familyId) = await _factory.SignedInParentAsync();
        var free = await client.GetFromJsonAsync<JsonElement>("/api/v1/billing/entitlement");
        Assert.Equal("free", free.GetProperty("plan").GetString());
        Assert.Equal("none", free.GetProperty("status").GetString());
        Assert.Equal(1, free.GetProperty("maxProfiles").GetInt32());

        await _factory.GivePlanAsync(familyId, EntitlementPlan.Family);
        var response = await client.GetAsync("/api/v1/billing/entitlement");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var family = JsonDocument.Parse(body).RootElement;
        Assert.Equal("family", family.GetProperty("plan").GetString());
        Assert.Equal("active", family.GetProperty("status").GetString());
        Assert.Equal("web", family.GetProperty("source").GetString());
        Assert.Equal(4, family.GetProperty("maxProfiles").GetInt32());
        Assert.DoesNotContain("opaque-provider-ref", body, StringComparison.Ordinal);
        Assert.DoesNotContain("providerReference", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_family_never_sees_another_familys_entitlement()
    {
        var (premiumClient, premiumFamily) = await _factory.SignedInParentAsync();
        await _factory.GivePlanAsync(premiumFamily, EntitlementPlan.Family);
        var (otherClient, _) = await _factory.SignedInParentAsync();

        var other = await otherClient.GetFromJsonAsync<JsonElement>("/api/v1/billing/entitlement");
        Assert.Equal("free", other.GetProperty("plan").GetString());
        // A client-supplied family id is ignored: the route has no such parameter, so it cannot select another family.
        var probe = await otherClient.GetFromJsonAsync<JsonElement>($"/api/v1/billing/entitlement?familyId={premiumFamily}");
        Assert.Equal("free", probe.GetProperty("plan").GetString());
        var own = await premiumClient.GetFromJsonAsync<JsonElement>("/api/v1/billing/entitlement");
        Assert.Equal("family", own.GetProperty("plan").GetString());
    }

    [Fact]
    public async Task Anonymous_callers_get_401()
    {
        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/billing/entitlement")).StatusCode);
    }
}
