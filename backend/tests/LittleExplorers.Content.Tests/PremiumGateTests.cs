using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.Modules.Content.Services;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Content.Tests;

/// <summary>Premium content gate (F04-R9, F04 acceptance 5, ADR-0007 section 2, slice S1).</summary>
public sealed class PremiumGateTests
{
    private const string Base = "/api/v1";
    private const string FreeText = "FREE-ТЕКСТ";
    private const string Secret = "TAJNA-ПРЕМИУМ";
    private static readonly string[] SecretFields = ["shortAnswer", "levels", "layers", "learningObjective", "sources", "quiz", "revision"];

    /// <summary>Publishes Macedonian release 1 with one free and one premium question; every premium text field carries <see cref="Secret"/>.</summary>
    private static async Task<(HttpClient Admin, Guid Free, Guid Premium)> PublishMixedAsync(ContentApiFactory f)
    {
        var admin = await f.AdminAsync();
        var cat = await admin.PostAsJsonAsync($"{Base}/cms/categories", new { slug = "space", sortOrder = 1 });
        cat.EnsureSuccessStatusCode();
        var categoryId = (await cat.Content.ReadFromJsonAsync<IdDto>())!.Id;
        var free = await AddQuestionAsync(admin, categoryId, true, FreeText);
        var premium = await AddQuestionAsync(admin, categoryId, false, Secret);
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        return (admin, free, premium);
    }

    private static async Task<Guid> AddQuestionAsync(HttpClient admin, Guid categoryId, bool isFree, string marker)
    {
        var q = await admin.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId, tags = new[] { "sky" }, ageBands = new[] { "5-7" }, isFree });
        q.EnsureSuccessStatusCode();
        var id = (await q.Content.ReadFromJsonAsync<IdDto>())!.Id;
        (await admin.PostAsJsonAsync($"{Base}/cms/questions/{id}/sources", new { citation = $"{marker}-извор", url = "https://example.org/x", dateChecked = "2026-12-01" })).EnsureSuccessStatusCode();
        var body = new
        {
            title = $"Наслов {marker}", shortAnswer = $"Кратко {marker}",
            level5To7 = $"Ниво1 {marker}", level8To10 = $"Ниво2 {marker}", level11To12 = $"Ниво3 {marker}",
            learningObjective = $"Цел {marker}", method = "original", engine = (string?)null,
            quiz = new[] { new { kind = "true_false", prompt = $"Прашање {marker}", options = new[] { "Точно", "Неточно" }, correctIndex = 0 } },
        };
        (await admin.PutAsJsonAsync($"{Base}/cms/questions/{id}/translations/mk", body)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"{Base}/cms/questions/{id}/translations/mk/check", null)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"{Base}/cms/questions/{id}/translations/mk/approve", null)).EnsureSuccessStatusCode();
        return id;
    }

    private static JsonElement QuestionOf(string json, Guid id)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("questions").EnumerateArray().Single(q => q.GetProperty("id").GetGuid() == id).Clone();
    }

    [Theory]
    [InlineData("latest")]
    [InlineData("1")]
    public async Task The_anonymous_release_shows_premium_questions_by_title_only(string path)
    {
        using var f = new ContentApiFactory();
        var (_, freeId, premiumId) = await PublishMixedAsync(f);
        var response = await f.CreateClient().GetAsync($"{Base}/content/releases/mk/{path}");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(Secret, body.Replace($"Наслов {Secret}", "", StringComparison.Ordinal), StringComparison.Ordinal);
        var premium = QuestionOf(body, premiumId);
        Assert.Equal($"Наслов {Secret}", premium.GetProperty("title").GetString());
        Assert.False(premium.GetProperty("isFree").GetBoolean());
        Assert.Equal(new[] { "ageBands", "categoryId", "id", "isFree", "tags", "title" },
            premium.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());
        foreach (var field in SecretFields) Assert.False(premium.TryGetProperty(field, out _), field);

        // free content is complete, so the free tier works offline from the catalog
        var free = QuestionOf(body, freeId);
        Assert.True(free.GetProperty("isFree").GetBoolean());
        Assert.Equal($"Кратко {FreeText}", free.GetProperty("shortAnswer").GetString());
        Assert.Equal(1, free.GetProperty("quiz").GetArrayLength());
        Assert.Contains("space", body, StringComparison.Ordinal); // categories travel with the catalog
    }

    [Fact]
    public async Task The_full_release_needs_a_token_anonymous_callers_get_401()
    {
        using var f = new ContentApiFactory();
        await PublishMixedAsync(f);
        var anon = f.CreateClient();
        foreach (var path in new[] { "latest/full", "1/full" })
        {
            var response = await anon.GetAsync($"{Base}/content/releases/mk/{path}");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.DoesNotContain(Secret, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task A_signed_in_free_family_and_even_staff_get_403_on_the_full_release()
    {
        using var f = new ContentApiFactory();
        var (admin, _, _) = await PublishMixedAsync(f);
        var parent = await f.ParentAsync();
        foreach (var client in new[] { parent, admin })
            foreach (var path in new[] { "latest/full", "1/full" })
            {
                var response = await client.GetAsync($"{Base}/content/releases/mk/{path}");
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
                Assert.DoesNotContain(Secret, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            }
    }

    [Fact]
    public async Task An_entitled_family_gets_the_full_release_privately_with_its_own_checksum()
    {
        var familyId = Guid.NewGuid();
        using var f = new ContentApiFactory();
        var (admin, _, premiumId) = await PublishMixedAsync(f);
        await f.GrantAsync(familyId); // an active Billing row: this is what opens the gate (F06-R1)
        var cms = (await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/releases"))!.Single();
        var parent = await f.ParentAsync("premium", familyId);

        foreach (var path in new[] { "latest/full", "1/full" })
        {
            var response = await parent.GetAsync($"{Base}/content/releases/mk/{path}");
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal($"Кратко {Secret}", QuestionOf(body, premiumId).GetProperty("shortAnswer").GetString());
            Assert.Equal($"\"{cms.GetProperty("checksum").GetString()}\"", response.Headers.ETag!.Tag);
            Assert.Equal(cms.GetProperty("checksum").GetString(), Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant());
            var cache = response.Headers.CacheControl!;
            Assert.True(cache.Private);
            Assert.False(cache.Public);
            Assert.Contains("Authorization", response.Headers.Vary);
        }

        var revalidate = new HttpRequestMessage(HttpMethod.Get, $"{Base}/content/releases/mk/latest/full");
        revalidate.Headers.IfNoneMatch.Add(new EntityTagHeaderValue($"\"{cms.GetProperty("checksum").GetString()}\""));
        Assert.Equal(HttpStatusCode.NotModified, (await parent.SendAsync(revalidate)).StatusCode);

        // entitlement belongs to the family in the token: another family is still refused
        Assert.Equal(HttpStatusCode.Forbidden, (await (await f.ParentAsync("other")).GetAsync($"{Base}/content/releases/mk/latest/full")).StatusCode);
        // unknown release for an entitled family is a plain 404
        Assert.Equal(HttpStatusCode.NotFound, (await parent.GetAsync($"{Base}/content/releases/en/latest/full")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await parent.GetAsync($"{Base}/content/releases/mk/9/full")).StatusCode);
    }

    [Fact]
    public async Task Billing_decides_when_it_is_registered_and_the_dev_switch_no_longer_opens_the_gate()
    {
        using var f = new ContentApiFactory(new() { ["Learning:AllPremiumOpen"] = "true" });
        await PublishMixedAsync(f);
        using (var scope = f.Services.CreateScope())
            Assert.IsType<EntitlementService>(scope.ServiceProvider.GetRequiredService<IEntitlementReader>()); // host test: not the stub
        Assert.Equal(HttpStatusCode.Forbidden, (await (await f.ParentAsync()).GetAsync($"{Base}/content/releases/mk/latest/full")).StatusCode);
    }

    [Theory]
    [InlineData("family")]
    [InlineData("expired")]
    [InlineData("revoked")]
    public async Task The_gate_follows_the_row_plan_expiry_and_revocation(string kind)
    {
        var familyId = Guid.NewGuid();
        using var f = new ContentApiFactory();
        await PublishMixedAsync(f);
        var parent = await f.ParentAsync("row", familyId);
        var expected = HttpStatusCode.Forbidden;
        switch (kind)
        {
            case "family":
                await f.GrantAsync(familyId, EntitlementPlan.Family, DateTime.UtcNow.AddDays(30));
                expected = HttpStatusCode.OK;
                break;
            case "expired":
                await f.GrantAsync(familyId, EntitlementPlan.Premium, DateTime.UtcNow.AddMinutes(-1));
                break;
            default:
                await f.RevokeAsync(await f.GrantAsync(familyId));
                break;
        }
        Assert.Equal(expected, (await parent.GetAsync($"{Base}/content/releases/mk/latest/full")).StatusCode);
    }

    [Fact]
    public async Task The_dev_switch_opens_all_premium_content_to_any_signed_in_family()
    {
        using var f = new ContentApiFactory(new() { ["Learning:AllPremiumOpen"] = "true" }) { WithoutBilling = true };
        await PublishMixedAsync(f);
        var response = await (await f.ParentAsync()).GetAsync($"{Base}/content/releases/mk/latest/full");
        response.EnsureSuccessStatusCode();
        Assert.Contains($"Кратко {Secret}", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        // still never anonymous
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().GetAsync($"{Base}/content/releases/mk/latest/full")).StatusCode);
    }

    [Fact]
    public async Task Catalog_and_full_are_each_signed_over_the_bytes_they_serve()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var familyId = Guid.NewGuid();
        var settings = new Dictionary<string, string> { ["Content:Signing:PrivateKeyPem"] = ecdsa.ExportPkcs8PrivateKeyPem() };
        using var f = new ContentApiFactory(settings);
        await PublishMixedAsync(f);
        await f.GrantAsync(familyId);
        var parent = await f.ParentAsync("premium", familyId);
        var publicPem = ecdsa.ExportSubjectPublicKeyInfoPem();

        var catalog = await f.CreateClient().GetAsync($"{Base}/content/releases/mk/latest");
        var full = await parent.GetAsync($"{Base}/content/releases/mk/latest/full");
        foreach (var response in new[] { catalog, full })
        {
            response.EnsureSuccessStatusCode();
            Assert.Equal("ES256", response.Headers.GetValues("X-Release-Signature-Alg").Single());
            Assert.True(ReleaseSignature.Verify(publicPem, await response.Content.ReadAsByteArrayAsync(), response.Headers.GetValues("X-Release-Signature").Single()));
        }
        // the signatures are not interchangeable: the catalog signature does not cover the full payload
        Assert.NotEqual(catalog.Headers.GetValues("X-Release-Signature").Single(), full.Headers.GetValues("X-Release-Signature").Single());
        Assert.False(ReleaseSignature.Verify(publicPem, await full.Content.ReadAsByteArrayAsync(), catalog.Headers.GetValues("X-Release-Signature").Single()));
    }

    [Fact]
    public async Task The_version_list_describes_the_public_catalog_not_the_full_payload()
    {
        using var f = new ContentApiFactory();
        var (admin, _, _) = await PublishMixedAsync(f);
        var cms = (await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/releases"))!.Single();
        var anon = f.CreateClient();
        var listed = (await anon.GetFromJsonAsync<JsonElement[]>($"{Base}/content/releases/mk"))!.Single();
        Assert.Equal(cms.GetProperty("catalogChecksum").GetString(), listed.GetProperty("checksum").GetString());
        Assert.NotEqual(cms.GetProperty("checksum").GetString(), listed.GetProperty("checksum").GetString());
        var served = await anon.GetAsync($"{Base}/content/releases/mk/latest");
        Assert.Equal($"\"{listed.GetProperty("checksum").GetString()}\"", served.Headers.ETag!.Tag);
    }

    [Fact]
    public async Task A_release_published_before_the_split_gets_its_catalog_on_first_read_and_its_payload_is_untouched()
    {
        using var f = new ContentApiFactory();
        var (_, _, premiumId) = await PublishMixedAsync(f);
        string before;
        using (var db = f.NewContentDb())
        {
            before = (await db.ContentReleases.AsNoTracking().SingleAsync()).PayloadJson;
            // what a release looks like right after the migration: catalog columns empty
            await db.ContentReleases.ExecuteUpdateAsync(s => s
                .SetProperty(r => r.CatalogJson, (string?)null).SetProperty(r => r.CatalogChecksum, (string?)null));
        }

        var body = await f.CreateClient().GetStringAsync($"{Base}/content/releases/mk/latest");
        Assert.False(QuestionOf(body, premiumId).TryGetProperty("shortAnswer", out _));
        Assert.DoesNotContain($"Кратко {Secret}", body, StringComparison.Ordinal);

        using var after = f.NewContentDb();
        var row = await after.ContentReleases.AsNoTracking().SingleAsync();
        Assert.Equal(body, row.CatalogJson);
        Assert.Equal(row.CatalogChecksum, ReleaseCatalog.ChecksumOf(body));
        Assert.Equal(before, row.PayloadJson);

        // a half-filled row (checksum missing) is repaired too instead of failing
        await after.ContentReleases.ExecuteUpdateAsync(s => s.SetProperty(r => r.CatalogChecksum, (string?)null));
        Assert.Equal(HttpStatusCode.OK, (await f.CreateClient().GetAsync($"{Base}/content/releases/mk/latest")).StatusCode);

        // the version list also repairs a release that was never read through the catalog URL
        await after.ContentReleases.ExecuteUpdateAsync(s => s.SetProperty(r => r.CatalogJson, (string?)null).SetProperty(r => r.CatalogChecksum, (string?)null));
        var listed = (await f.CreateClient().GetFromJsonAsync<JsonElement[]>($"{Base}/content/releases/mk"))!.Single();
        Assert.Equal(row.CatalogChecksum, listed.GetProperty("checksum").GetString());
    }

    [Fact]
    public void Catalog_build_keeps_only_allow_listed_fields_and_treats_a_missing_free_flag_as_locked()
    {
        const string payload = """
            {"language":"mk","version":1,"createdAt":"2026-12-10T00:00:00+00:00","categories":[{"id":"c","slug":"s","name":"n"}],
             "questions":[
              {"id":"a","categoryId":"c","tags":["t"],"ageBands":["5-7"],"isFree":true,"title":"A","shortAnswer":"free answer","quiz":[{"correctIndex":0}],"newField":"x"},
              {"id":"b","categoryId":"c","tags":["t"],"ageBands":["5-7"],"isFree":false,"title":"B","shortAnswer":"locked","levels":{"age5to7":"l"},"layers":[{"band":"5-7","text":"l"}],"newField":"y"},
              {"id":"c","categoryId":"c","tags":[],"ageBands":[],"title":"C","shortAnswer":"no flag"},
              {"id":"d","categoryId":"c","tags":[],"ageBands":[],"isFree":"true","title":"D","shortAnswer":"string flag"}]}
            """;
        using var doc = JsonDocument.Parse(ReleaseCatalog.Build(payload));
        var catalog = doc.RootElement;
        Assert.Equal("mk", catalog.GetProperty("language").GetString());
        Assert.Equal(1, catalog.GetProperty("categories").GetArrayLength());
        var questions = catalog.GetProperty("questions").EnumerateArray().ToDictionary(q => q.GetProperty("id").GetString()!);

        Assert.Equal("free answer", questions["a"].GetProperty("shortAnswer").GetString());
        Assert.True(questions["a"].TryGetProperty("newField", out _)); // free questions are public as a whole
        foreach (var id in new[] { "b", "c", "d" })
        {
            Assert.Equal(new[] { "ageBands", "categoryId", "id", "isFree", "tags", "title" },
                questions[id].EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());
            Assert.False(questions[id].GetProperty("isFree").GetBoolean());
        }
    }

    [Fact]
    public async Task The_stub_entitlement_reader_is_closed_by_default_and_opens_only_by_configuration()
    {
        var family = Guid.NewGuid();
        IEntitlementReader Reader(Dictionary<string, string?> values) => new StubEntitlementReader(new ConfigurationBuilder().AddInMemoryCollection(values).Build());

        Assert.False(await Reader(new()).HasPremiumAsync(family));
        Assert.True(await Reader(new() { ["Learning:AllPremiumOpen"] = "true" }).HasPremiumAsync(family));
        Assert.False(await Reader(new() { ["Learning:AllPremiumOpen"] = "false" }).HasPremiumAsync(family));
        var listed = Reader(new() { ["Entitlements:Stub:PremiumFamilyIds:0"] = family.ToString(), ["Entitlements:Stub:PremiumFamilyIds:1"] = "not-a-guid" });
        Assert.True(await listed.HasPremiumAsync(family));
        Assert.False(await listed.HasPremiumAsync(Guid.NewGuid()));
    }

    private sealed record IdDto(Guid Id);
}
