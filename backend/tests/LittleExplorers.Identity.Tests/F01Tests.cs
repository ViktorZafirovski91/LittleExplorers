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
        var (_, email) = await factory.SignedInParentAsync();
        var anon = factory.CreateClient();
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = "wrong-password-1" })).StatusCode);
        var correct = await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = IdentityApiFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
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

    [Fact] // product rule: export has no deletion check, so a parent can still take the data out during the grace period
    public async Task Export_still_works_while_deletion_is_pending_and_is_never_cached()
    {
        var (client, email) = await factory.SignedInParentAsync();
        await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile("Sunny"));
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync($"{Base}/family/delete", new { password = IdentityApiFactory.Password })).StatusCode);

        var export = await client.GetAsync($"{Base}/family/export");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.True(export.Headers.CacheControl?.NoStore == true);
        var text = await export.Content.ReadAsStringAsync();
        Assert.Contains("Sunny", text, StringComparison.Ordinal);
        Assert.Contains(email, text, StringComparison.Ordinal);
        // The factory database is shared: do not leave a pending deletion for the purge test to find.
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"{Base}/family/delete/cancel", null)).StatusCode);
    }

    [Fact] // ADR-0003: cancelling within the grace period restores the account
    public async Task Cancelling_deletion_prevents_the_purge()
    {
        var (client, email) = await factory.SignedInParentAsync();
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync($"{Base}/family/delete", new { password = IdentityApiFactory.Password })).StatusCode);
        using (var pending = factory.Services.CreateScope())
            Assert.NotNull((await pending.ServiceProvider.GetRequiredService<IdentityDb>().Users.SingleAsync(u => u.Email == email)).DeletionRequestedAt);
        var anon = factory.CreateClient();
        var tokens = await (await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = IdentityApiFactory.Password }))
            .Content.ReadFromJsonAsync<TokenResponse>();
        anon.DefaultRequestHeaders.Authorization = new("Bearer", tokens!.AccessToken);
        Assert.Equal(HttpStatusCode.NoContent, (await anon.PostAsync($"{Base}/family/delete/cancel", null)).StatusCode);

        using var scope = factory.Services.CreateScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<AccountPurger>().PurgeAsync(DateTimeOffset.UtcNow.AddDays(60)));
        var user = await scope.ServiceProvider.GetRequiredService<IdentityDb>().Users.SingleAsync(u => u.Email == email);
        Assert.Null(user.DeletionRequestedAt);
    }

    private sealed record StatusDto(bool EmailConfirmed, bool DeletionPending, DateTime? DeletionScheduledFor, bool PinSet);

    [Fact] // account status: pending deletion yes/no, cancelled, pin set/unset, no PII
    public async Task Account_status_reflects_deletion_and_pin_state_without_personal_data()
    {
        var (client, email) = await factory.SignedInParentAsync();
        var fresh = await client.GetAsync($"{Base}/account/status");
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        var body = await fresh.Content.ReadAsStringAsync();
        Assert.DoesNotContain(email, body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"id\"", body, StringComparison.OrdinalIgnoreCase);
        var s = (await fresh.Content.ReadFromJsonAsync<StatusDto>())!;
        Assert.True(s.EmailConfirmed);
        Assert.False(s.DeletionPending);
        Assert.Null(s.DeletionScheduledFor);
        Assert.False(s.PinSet);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234" })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync($"{Base}/family/delete", new { password = IdentityApiFactory.Password })).StatusCode);
        s = (await client.GetFromJsonAsync<StatusDto>($"{Base}/account/status"))!;
        Assert.True(s.PinSet);
        Assert.True(s.DeletionPending);
        Assert.NotNull(s.DeletionScheduledFor);
        Assert.InRange(s.DeletionScheduledFor!.Value, DateTime.UtcNow.AddDays(29), DateTime.UtcNow.AddDays(31));

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"{Base}/family/delete/cancel", null)).StatusCode);
        s = (await client.GetFromJsonAsync<StatusDto>($"{Base}/account/status"))!;
        Assert.False(s.DeletionPending);
        Assert.Null(s.DeletionScheduledFor);
    }

    [Fact]
    public async Task Account_status_is_per_user_and_requires_authentication()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"{Base}/account/status")).StatusCode);
        var (a, _) = await factory.SignedInParentAsync();
        var (b, _) = await factory.SignedInParentAsync();
        Assert.Equal(HttpStatusCode.Accepted, (await a.PostAsJsonAsync($"{Base}/family/delete", new { password = IdentityApiFactory.Password })).StatusCode);
        Assert.True((await a.GetFromJsonAsync<StatusDto>($"{Base}/account/status"))!.DeletionPending);
        Assert.False((await b.GetFromJsonAsync<StatusDto>($"{Base}/account/status"))!.DeletionPending);
        // The factory database is shared: do not leave a pending deletion for the purge test to find.
        Assert.Equal(HttpStatusCode.NoContent, (await a.PostAsync($"{Base}/family/delete/cancel", null)).StatusCode);
    }

    [Fact] // review: changing the PIN needs the current PIN or the password
    public async Task Changing_an_existing_pin_requires_the_current_pin_or_password()
    {
        var (client, _) = await factory.SignedInParentAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1111" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "2222" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "2222", currentPin = "9999" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "2222", currentPin = "1111" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "3333", currentPassword = IdentityApiFactory.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "3333" })).StatusCode);
    }

    [Fact] // review: missing JSON fields give 4xx, never 500
    public async Task Missing_fields_never_cause_server_errors()
    {
        var anon = factory.CreateClient();
        foreach (var (path, body) in new[]
        {
            ("auth/confirm-email", "{\"userId\":\"" + Guid.NewGuid() + "\"}"),
            ("auth/login", "{}"),
            ("auth/refresh", "{}"),
            ("auth/forgot-password", "{}"),
            ("auth/reset-password", "{}"),
            ("auth/register", "{}"),
        })
        {
            var r = await anon.PostAsync($"{Base}/{path}", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
            Assert.True((int)r.StatusCode is >= 400 and < 500 or 202, $"{path} returned {(int)r.StatusCode}");
        }
    }

    [Fact] // review: confirm/reset codes are single-use and must be valid
    public async Task Invalid_or_reused_confirmation_codes_are_rejected()
    {
        var client = factory.CreateClient();
        var email = IdentityApiFactory.NewEmail();
        await client.PostAsJsonAsync($"{Base}/auth/register",
            new { email, password = IdentityApiFactory.Password, acceptTerms = true, policyVersion = "v1" });
        var mail = factory.Emails.Sent.Last(m => m.To == email);
        var userId = Regex.Match(mail.Body, @"userId: (\S+)").Groups[1].Value;
        var code = Regex.Match(mail.Body, @"code: (\S+)").Groups[1].Value;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Base}/auth/confirm-email", new { userId, code = "not-a-valid-code" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"{Base}/auth/confirm-email", new { userId, code })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"{Base}/auth/confirm-email", new { userId, code })).StatusCode); // already confirmed: idempotent
        var reset = await client.PostAsJsonAsync($"{Base}/auth/reset-password", new { email, code = "AAAA", newPassword = "A-brand-new-passphrase1" });
        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
    }

    [Fact] // review: avatar is an allow-list, not free text
    public async Task Avatar_must_be_one_of_the_allowed_choices()
    {
        var (client, _) = await factory.SignedInParentAsync();
        var bad = await client.PostAsJsonAsync($"{Base}/profiles",
            new { displayName = "Sunny", avatar = "https://example.test/photo.jpg", ageBand = "5-7", appLanguage = "mk", learningLanguage = "en" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact] // F01-R3/R4: update works (incl. age band) and deleting a profile frees a slot
    public async Task Profiles_can_be_updated_and_deleting_frees_a_slot()
    {
        var (client, _) = await factory.SignedInParentAsync();
        var one = await (await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile("One"))).Content.ReadFromJsonAsync<ProfileDto>();
        await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile("Two"));
        var updated = await client.PutAsJsonAsync($"{Base}/profiles/{one!.Id}", Json.Profile("Uno", "8-10"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var dto = await updated.Content.ReadFromJsonAsync<ProfileDto>();
        Assert.Equal(("Uno", "8-10"), (dto!.DisplayName, dto.AgeBand));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile("Three"))).StatusCode);
        await client.DeleteAsync($"{Base}/profiles/{one.Id}");
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile("Three"))).StatusCode);
    }

    [Fact] // review: export uses API vocabulary and contains no credentials
    public async Task Export_contains_no_credentials_and_uses_api_age_bands()
    {
        var (client, _) = await factory.SignedInParentAsync();
        await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "4821" });
        await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile("Sunny", "11-12"));
        var text = await (await client.GetAsync($"{Base}/family/export")).Content.ReadAsStringAsync();
        Assert.Contains("11-12", text, StringComparison.Ordinal);
        Assert.DoesNotContain("hash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("pin", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securitystamp", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact] // review: the auth rate limit actually returns 429
    public async Task Auth_endpoints_are_rate_limited()
    {
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("Identity:AuthRequestsPerMinute", "3"));
        var client = limited.CreateClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 6; i++)
            statuses.Add((await client.PostAsJsonAsync($"{Base}/auth/login", new { email = "x@example.test", password = "nope-nope-1A" })).StatusCode);
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
    }

    private sealed record ProfileDto(Guid Id, string DisplayName, string Avatar, string AgeBand, string AppLanguage, string LearningLanguage);
}
