using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LittleExplorers.Modules.Content.Services;

namespace LittleExplorers.Content.Tests;

/// <summary>Release payload signing (ADR-0004 addendum, F02-R7).</summary>
public sealed class SigningTests
{
    private const string Base = "/api/v1";

    private static string NewKeyPem(ECCurve? curve = null)
    {
        using var key = ECDsa.Create(curve ?? ECCurve.NamedCurves.nistP256);
        return key.ExportPkcs8PrivateKeyPem();
    }

    private static string PublicPemOf(string privatePem)
    {
        using var key = ECDsa.Create();
        key.ImportFromPem(privatePem);
        return key.ExportSubjectPublicKeyInfoPem();
    }

    private static Dictionary<string, string> Signing(string pem) => new() { ["Content:Signing:PrivateKeyPem"] = pem };

    /// <summary>One approved Macedonian question, published as the (self-approving) bootstrap Admin. Returns the admin client.</summary>
    private static async Task<HttpClient> PublishOneAsync(ContentApiFactory f, string language = "mk")
    {
        var admin = await f.AdminAsync();
        var cat = await admin.PostAsJsonAsync($"{Base}/cms/categories", new { slug = "space", sortOrder = 1 });
        cat.EnsureSuccessStatusCode();
        var categoryId = (await cat.Content.ReadFromJsonAsync<IdDto>())!.Id;
        var q = await admin.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId, tags = new[] { "sky" }, ageBands = new[] { "5-7" }, isFree = true });
        q.EnsureSuccessStatusCode();
        var id = (await q.Content.ReadFromJsonAsync<IdDto>())!.Id;
        (await admin.PostAsJsonAsync($"{Base}/cms/questions/{id}/sources", new { citation = "NASA Space Place", url = "https://spaceplace.nasa.gov/blue-sky/", dateChecked = "2026-12-01" })).EnsureSuccessStatusCode();
        var body = new
        {
            title = "Зошто е небото сино?", shortAnswer = "Затоа што сината светлина се расејува најмногу.",
            level5To7 = "Сончевата светлина има многу бои.", level8To10 = "Атмосферата ја расејува сината светлина повеќе.",
            level11To12 = "Рејлиевото расејување зависи од бранова должина.", learningObjective = "Расејување", method = "original", engine = (string?)null,
            quiz = new[] { new { kind = "true_false", prompt = "Небото е сино поради расејување.", options = new[] { "Точно", "Неточно" }, correctIndex = 0 } },
        };
        (await admin.PutAsJsonAsync($"{Base}/cms/questions/{id}/translations/{language}", body)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"{Base}/cms/questions/{id}/translations/{language}/check", null)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"{Base}/cms/questions/{id}/translations/{language}/approve", null)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"{Base}/cms/releases/{language}", null)).EnsureSuccessStatusCode();
        return admin;
    }

    [Fact]
    public async Task A_published_release_is_signed_and_the_signature_verifies_against_the_served_public_key()
    {
        var pem = NewKeyPem();
        using var f = new ContentApiFactory(Signing(pem));
        var admin = await PublishOneAsync(f);
        var anon = f.CreateClient();

        foreach (var path in new[] { "latest", "1" })
        {
            var response = await anon.GetAsync($"{Base}/content/releases/mk/{path}");
            response.EnsureSuccessStatusCode();
            var bytes = await response.Content.ReadAsByteArrayAsync();
            var signature = response.Headers.GetValues("X-Release-Signature").Single();
            var keyId = response.Headers.GetValues("X-Release-Key-Id").Single();
            Assert.Equal("ES256", response.Headers.GetValues("X-Release-Signature-Alg").Single());

            var keys = (await anon.GetFromJsonAsync<JsonElement>($"{Base}/content/signing-keys")).GetProperty("keys");
            var key = keys.EnumerateArray().Single(k => k.GetProperty("keyId").GetString() == keyId);
            Assert.Equal("active", key.GetProperty("status").GetString());
            var publicPem = key.GetProperty("publicKeyPem").GetString()!;
            Assert.Equal(PublicPemOf(pem).ReplaceLineEndings("\n"), publicPem.ReplaceLineEndings("\n"));

            Assert.True(ReleaseSignature.Verify(publicPem, bytes, signature));
            // any change to the payload invalidates it
            var tampered = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("Зошто", "Зошто?", StringComparison.Ordinal));
            Assert.False(ReleaseSignature.Verify(publicPem, tampered, signature));
        }

        var list = (await anon.GetFromJsonAsync<JsonElement[]>($"{Base}/content/releases/mk"))!.Single();
        Assert.False(string.IsNullOrEmpty(list.GetProperty("signature").GetString()));
        var cms = (await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/releases"))!.Single();
        Assert.True(cms.GetProperty("signed").GetBoolean());
    }

    [Fact]
    public async Task The_signature_is_also_sent_with_a_304_revalidation_and_is_rejected_by_a_different_key()
    {
        var pem = NewKeyPem();
        using var f = new ContentApiFactory(Signing(pem));
        await PublishOneAsync(f);
        var anon = f.CreateClient();
        var first = await anon.GetAsync($"{Base}/content/releases/mk/latest");
        var bytes = await first.Content.ReadAsByteArrayAsync();
        var signature = first.Headers.GetValues("X-Release-Signature").Single();

        var again = new HttpRequestMessage(HttpMethod.Get, $"{Base}/content/releases/mk/latest");
        again.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        var second = await anon.SendAsync(again);
        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Equal(signature, second.Headers.GetValues("X-Release-Signature").Single());

        Assert.False(ReleaseSignature.Verify(PublicPemOf(NewKeyPem()), bytes, signature));
    }

    [Fact]
    public async Task Without_a_key_releases_are_published_unsigned_and_no_keys_are_listed()
    {
        using var f = new ContentApiFactory();
        var admin = await PublishOneAsync(f);
        var anon = f.CreateClient();
        var response = await anon.GetAsync($"{Base}/content/releases/mk/latest");
        response.EnsureSuccessStatusCode();
        Assert.False(response.Headers.Contains("X-Release-Signature"));
        Assert.False(response.Headers.Contains("X-Release-Key-Id"));
        Assert.Empty((await anon.GetFromJsonAsync<JsonElement>($"{Base}/content/signing-keys")).GetProperty("keys").EnumerateArray());
        Assert.False((await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/releases"))!.Single().GetProperty("signed").GetBoolean());
    }

    [Fact]
    public void The_app_refuses_to_start_when_signing_is_required_but_no_key_is_set()
    {
        using var f = new ContentApiFactory(new() { ["Content:Signing:Required"] = "true" });
        Assert.ThrowsAny<Exception>(() => f.CreateClient());
    }

    [Fact]
    public void The_app_refuses_to_start_with_an_unusable_key()
    {
        using var f = new ContentApiFactory(Signing("not a pem"));
        Assert.ThrowsAny<Exception>(() => f.CreateClient());
    }

    [Fact]
    public void Only_the_p256_curve_is_accepted()
    {
        Assert.Throws<InvalidOperationException>(() => new ReleaseSigner(new SigningOptions { PrivateKeyPem = NewKeyPem(ECCurve.NamedCurves.nistP384) }));
        using var ok = new ReleaseSigner(new SigningOptions { PrivateKeyPem = NewKeyPem() });
        Assert.True(ok.IsConfigured);
    }

    [Fact]
    public void A_pem_with_escaped_newlines_from_an_environment_variable_is_accepted()
    {
        var oneLine = NewKeyPem().Replace("\r", "").Replace("\n", "\\n", StringComparison.Ordinal);
        using var signer = new ReleaseSigner(new SigningOptions { PrivateKeyPem = oneLine });
        Assert.NotNull(signer.Sign("{}"));
    }

    [Fact]
    public void Retired_keys_stay_listed_so_older_releases_still_verify_and_signatures_are_not_interchangeable()
    {
        var oldPem = NewKeyPem();
        using var oldSigner = new ReleaseSigner(new SigningOptions { PrivateKeyPem = oldPem });
        var signed = oldSigner.Sign("{\"v\":1}")!;

        using var current = new ReleaseSigner(new SigningOptions { PrivateKeyPem = NewKeyPem(), RetiredPublicKeysPem = [PublicPemOf(oldPem)] });
        Assert.Equal(2, current.PublicKeys.Count);
        Assert.Single(current.PublicKeys, k => k.Active);
        Assert.NotEqual(signed.KeyId, current.Sign("{\"v\":1}")!.KeyId);

        var payload = Encoding.UTF8.GetBytes("{\"v\":1}");
        Assert.True(ReleaseSignature.Verify(current.PublicKeys, signed.KeyId, payload, signed.Signature));
        Assert.False(ReleaseSignature.Verify(current.PublicKeys, "unknown", payload, signed.Signature));
        Assert.False(ReleaseSignature.Verify(current.PublicKeys, signed.KeyId, Encoding.UTF8.GetBytes("{\"v\":2}"), signed.Signature));
    }

    [Theory]
    [InlineData("")]
    [InlineData("%%%not-base64%%%")]
    [InlineData("AAAA")] // valid Base64, wrong length
    public void Verification_reports_malformed_signatures_as_invalid_instead_of_throwing(string signature)
    {
        var pem = PublicPemOf(NewKeyPem());
        Assert.False(ReleaseSignature.Verify(pem, "{}"u8, signature));
        Assert.False(ReleaseSignature.Verify("not a pem", "{}"u8, Convert.ToBase64String(new byte[64])));
    }

    private sealed record IdDto(Guid Id);
}
