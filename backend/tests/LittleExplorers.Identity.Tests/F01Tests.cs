using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Identity.Tests;

public sealed class F01Tests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    private static readonly string Base = "/api/v1";

    [Fact] // F01-R1, R2, R3; acceptance 1
    public async Task Parent_registers_confirms_signs_in_and_creates_a_profile()
    {
        var (client, _) = await factory.SignedInParentAsync();
        var created = await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var list = await client.GetFromJsonAsync<List<ProfileDto>>($"{Base}/profiles");
        Assert.Single(list!);
        Assert.Equal("5-7", list![0].AgeBand);
    }

    [Fact] // F01-R1
    public async Task Unconfirmed_email_cannot_sign_in()
    {
        var client = factory.CreateClient();
        var email = IdentityApiFactory.NewEmail();
        await client.PostAsJsonAsync($"{Base}/auth/register",
            new { email, password = IdentityApiFactory.Password, acceptTerms = true, policyVersion = "v1" });
        var login = await client.PostAsJsonAsync($"{Base}/auth/login", new { email, password = IdentityApiFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact] // business rule: duplicate registration does not reveal the account
    public async Task Duplicate_registration_looks_identical_to_a_new_one()
    {
        var (client, email) = await factory.SignedInParentAsync();
        var again = await client.PostAsJsonAsync($"{Base}/auth/register",
            new { email, password = IdentityApiFactory.Password, acceptTerms = true, policyVersion = "v1" });
        var fresh = await factory.CreateClient().PostAsJsonAsync($"{Base}/auth/register",
            new { email = IdentityApiFactory.NewEmail(), password = IdentityApiFactory.Password, acceptTerms = true, policyVersion = "v1" });
        Assert.Equal(HttpStatusCode.Accepted, fresh.StatusCode);
        Assert.Equal(fresh.StatusCode, again.StatusCode);
        Assert.Contains(factory.Emails.Sent, m => m.To == email && m.Subject.Contains("sign-up attempt", StringComparison.Ordinal));
    }

    [Fact] // F01-R7
    public async Task Registration_requires_consent_and_stores_a_consent_record()
    {
        var noConsent = await factory.CreateClient().PostAsJsonAsync($"{Base}/auth/register",
            new { email = IdentityApiFactory.NewEmail(), password = IdentityApiFactory.Password, acceptTerms = false, policyVersion = "v1" });
        Assert.Equal(HttpStatusCode.BadRequest, noConsent.StatusCode);

        var (_, email) = await factory.SignedInParentAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDb>();
        var user = await db.Users.SingleAsync(u => u.Email == email);
        var consent = await db.ConsentRecords.SingleAsync(c => c.FamilyId == user.Id);
        Assert.Equal("2026-12", consent.PolicyVersion);
    }

    [Fact] // acceptance 2
    public async Task A_parent_cannot_read_change_or_delete_another_familys_profile()
    {
        var (a, _) = await factory.SignedInParentAsync();
        var (b, _) = await factory.SignedInParentAsync();
        var profile = await (await a.PostAsJsonAsync($"{Base}/profiles", Json.Profile())).Content.ReadFromJsonAsync<ProfileDto>();

        Assert.Empty((await b.GetFromJsonAsync<List<ProfileDto>>($"{Base}/profiles"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"{Base}/profiles/{profile!.Id}", Json.Profile("Hacked"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"{Base}/profiles/{profile.Id}")).StatusCode);
        Assert.Equal("Sunny", (await a.GetFromJsonAsync<List<ProfileDto>>($"{Base}/profiles"))![0].DisplayName);
    }

    [Fact]
    public async Task Profile_endpoints_require_authentication()
    {
        var anon = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync($"{Base}/profiles")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync($"{Base}/family/export")).StatusCode);
    }

    [Theory] // F01-R4; acceptance 3
    [InlineData("realName")]
    [InlineData("dateOfBirth")]
    [InlineData("photo")]
    [InlineData("location")]
    public async Task Profile_with_personal_data_fields_is_rejected(string field)
    {
        var (client, _) = await factory.SignedInParentAsync();
        var body = $$"""{"displayName":"Sunny","avatar":"fox","ageBand":"5-7","appLanguage":"mk","learningLanguage":"en","{{field}}":"x"}""";
        var response = await client.PostAsync($"{Base}/profiles", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<List<ProfileDto>>($"{Base}/profiles"))!);
    }

    [Fact]
    public async Task Invalid_profile_values_are_rejected()
    {
        var (client, _) = await factory.SignedInParentAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Base}/profiles",
            new { displayName = "", avatar = "fox", ageBand = "5-7", appLanguage = "mk", learningLanguage = "en" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Base}/profiles",
            new { displayName = "Sunny", avatar = "fox", ageBand = "20", appLanguage = "mk", learningLanguage = "en" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Base}/profiles",
            new { displayName = "Sunny", avatar = "fox", ageBand = "5-7", appLanguage = "xx", learningLanguage = "en" })).StatusCode);
    }

    [Fact] // F01-R3; acceptance 4 (test factory limit = 2)
    public async Task Exceeding_the_plan_limit_is_refused_with_a_clear_message()
    {
        var (client, _) = await factory.SignedInParentAsync();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile("One"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile("Two"))).StatusCode);
        var third = await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile("Three"));
        Assert.Equal(HttpStatusCode.Conflict, third.StatusCode);
        Assert.Contains("up to 2", await third.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact] // F01-R3: deleting the last profile keeps the account
    public async Task Deleting_the_last_profile_keeps_the_account()
    {
        var (client, _) = await factory.SignedInParentAsync();
        var p = await (await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile())).Content.ReadFromJsonAsync<ProfileDto>();
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Base}/profiles/{p!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Base}/profiles")).StatusCode);
    }

    [Fact] // F01-R5; acceptance 5 (server side of the gate)
    public async Task Parent_pin_gate_accepts_the_right_pin_and_locks_after_repeated_failures()
    {
        var (client, _) = await factory.SignedInParentAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "12" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "4821" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "4821" })).StatusCode);

        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "0000" })).StatusCode);
        // now locked: even the correct PIN is refused
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "4821" })).StatusCode);
    }

    [Fact] // acceptance 7
    public async Task Repeated_failed_logins_lock_the_account()
    {
        var (client, email) = await factory.SignedInParentAsync();
        var anon = factory.CreateClient();
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = "wrong-password-1" })).StatusCode);
        var correct = await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = IdentityApiFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
        Assert.NotNull(client);
    }

    [Fact] // F01-R2
    public async Task Forgotten_password_can_be_reset_and_old_password_stops_working()
    {
        var (_, email) = await factory.SignedInParentAsync();
        var anon = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Accepted, (await anon.PostAsJsonAsync($"{Base}/auth/forgot-password", new { email })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await anon.PostAsJsonAsync($"{Base}/auth/forgot-password", new { email = "nobody@example.test" })).StatusCode);
        var mail = factory.Emails.Sent.Last(m => m.To == email && m.Subject.Contains("Reset", StringComparison.Ordinal));
        var code = Regex.Match(mail.Body, @"code: (\S+)").Groups[1].Value;
        var reset = await anon.PostAsJsonAsync($"{Base}/auth/reset-password", new { email, code, newPassword = "A-brand-new-passphrase1" });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = IdentityApiFactory.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = "A-brand-new-passphrase1" })).StatusCode);
    }

    [Fact] // F01-R2: refresh and sign-out
    public async Task Refresh_works_and_logout_revokes_the_refresh_token()
    {
        var (client, email) = await factory.SignedInParentAsync();
        var anon = factory.CreateClient();
        var tokens = await (await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = IdentityApiFactory.Password }))
            .Content.ReadFromJsonAsync<TokenResponse>();
        Assert.Equal(HttpStatusCode.OK, (await anon.PostAsJsonAsync($"{Base}/auth/refresh", new { refreshToken = tokens!.RefreshToken })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"{Base}/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync($"{Base}/auth/refresh", new { refreshToken = tokens.RefreshToken })).StatusCode);
    }

    [Fact] // F01-R6; acceptance 6
    public async Task Export_returns_family_data_and_deletion_purges_after_the_grace_period()
    {
        var (client, email) = await factory.SignedInParentAsync();
        await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile("Sunny"));

        var export = await client.GetAsync($"{Base}/family/export");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        var text = await export.Content.ReadAsStringAsync();
        Assert.Contains("Sunny", text, StringComparison.Ordinal);
        Assert.Contains(email, text, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"{Base}/family/delete", new { password = "wrong-password-1" })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync($"{Base}/family/delete", new { password = IdentityApiFactory.Password })).StatusCode);

        using var scope = factory.Services.CreateScope();
        var purger = scope.ServiceProvider.GetRequiredService<AccountPurger>();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDb>();
        var familyId = (await db.Users.SingleAsync(u => u.Email == email)).Id;
        Assert.True(await db.ChildProfiles.AnyAsync(p => p.FamilyId == familyId));
        Assert.Equal(0, await purger.PurgeAsync(DateTimeOffset.UtcNow.AddDays(29)));          // still inside the grace period
        Assert.True(await db.Users.AnyAsync(u => u.Email == email));
        Assert.Equal(1, await purger.PurgeAsync(DateTimeOffset.UtcNow.AddDays(31)));          // grace period over
        Assert.False(await db.Users.AnyAsync(u => u.Email == email));
        Assert.False(await db.ChildProfiles.AnyAsync(p => p.FamilyId == familyId));
        Assert.False(await db.ConsentRecords.AnyAsync(c => c.FamilyId == familyId));
    }

    [Fact] // ADR-0003: cancelling within the grace period restores the account
    public async Task Cancelling_deletion_prevents_the_purge()
    {
        var (client, email) = await factory.SignedInParentAsync();
        await client.PostAsJsonAsync($"{Base}/family/delete", new { password = IdentityApiFactory.Password });
        var anon = factory.CreateClient();
        var tokens = await (await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = IdentityApiFactory.Password }))
            .Content.ReadFromJsonAsync<TokenResponse>();
        anon.DefaultRequestHeaders.Authorization = new("Bearer", tokens!.AccessToken);
        Assert.Equal(HttpStatusCode.NoContent, (await anon.PostAsync($"{Base}/family/delete/cancel", null)).StatusCode);

        using var scope = factory.Services.CreateScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<AccountPurger>().PurgeAsync(DateTimeOffset.UtcNow.AddDays(60)));
    }

    private sealed record ProfileDto(Guid Id, string DisplayName, string Avatar, string AgeBand, string AppLanguage, string LearningLanguage);
}
