using System.Net;
using System.Net.Http.Json;
using LittleExplorers.Modules.Identity.Data;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Identity.Tests;

/// <summary>Independent QA regression tests for F01 (docs/02_FUNCTIONALITY/F01_ACCOUNTS_PROFILES/QA_REPORT_F01.md).</summary>
public sealed class QaF01Tests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    private const string Base = "/api/v1";

    [Fact] // QA D1: over-long email / policy version used to be a 500, and the version case left an account without a consent record (F01-R7)
    public async Task Registration_with_over_long_email_or_policy_version_is_a_400_and_creates_no_account()
    {
        var anon = factory.CreateClient();
        var longEmail = new string('a', 250) + "@example.test";
        var r1 = await anon.PostAsJsonAsync($"{Base}/auth/register", new { email = longEmail, password = IdentityApiFactory.Password, acceptTerms = true, policyVersion = "v1" });
        Assert.Equal(HttpStatusCode.BadRequest, r1.StatusCode);

        var email = IdentityApiFactory.NewEmail();
        var r2 = await anon.PostAsJsonAsync($"{Base}/auth/register", new { email, password = IdentityApiFactory.Password, acceptTerms = true, policyVersion = new string('v', 33) });
        Assert.Equal(HttpStatusCode.BadRequest, r2.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDb>();
        Assert.False(db.Users.Any(u => u.Email == email || u.Email == longEmail));
    }

    [Fact] // QA D2: the current-PIN check of PUT /family/pin was an unlimited 4-digit oracle that ignored the verify lock
    public async Task Changing_the_pin_counts_wrong_current_pins_and_respects_the_lock()
    {
        var (client, _) = await factory.SignedInParentAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234" })).StatusCode);
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "7777", currentPin = "000" + i })).StatusCode);
        // locked: the right current PIN no longer changes it, and verify is locked too
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "7777", currentPin = "1234" })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "1234" })).StatusCode);
    }

    [Fact] // QA D2b: a lock set by /pin/verify also blocks the change endpoint
    public async Task A_lock_from_verify_blocks_changing_the_pin()
    {
        var (client, _) = await factory.SignedInParentAsync();
        await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234" });
        for (var i = 0; i < 5; i++) await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "0000" });
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "7777", currentPin = "1234" })).StatusCode);
    }

    [Fact] // QA D3: SetPinRequest accepted unknown members while every other contract rejects them
    public async Task Set_pin_rejects_unknown_members()
    {
        var (client, _) = await factory.SignedInParentAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234", dateOfBirth = "2015-01-01" })).StatusCode);
    }

    [Fact] // QA D4: reset-password answered differently for a known and an unknown email (account enumeration)
    public async Task Reset_password_answers_alike_for_known_and_unknown_emails()
    {
        var (_, email) = await factory.SignedInParentAsync();
        var anon = factory.CreateClient();
        var code = Convert.ToBase64String("not-a-real-token"u8.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var known = await anon.PostAsJsonAsync($"{Base}/auth/reset-password", new { email, code, newPassword = "Another-Pass-12345" });
        var unknown = await anon.PostAsJsonAsync($"{Base}/auth/reset-password", new { email = IdentityApiFactory.NewEmail(), code, newPassword = "Another-Pass-12345" });
        Assert.Equal(known.StatusCode, unknown.StatusCode);
        Assert.Equal(await known.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
    }
}
