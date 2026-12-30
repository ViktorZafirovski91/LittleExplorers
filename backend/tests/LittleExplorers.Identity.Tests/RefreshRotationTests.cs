using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Domain;
using LittleExplorers.Modules.Identity.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Identity.Tests;

/// <summary>ADR-0010 S1: stateful single-use refresh tokens, grace window, reuse detection, revocation, legacy exchange and purge.</summary>
public abstract class RefreshRotationCases(bool postgres) : IDisposable
{
    private static readonly TimeSpan PastGrace = TimeSpan.FromSeconds(25);
    private readonly List<RotationHost> _hosts = [];

    protected RotationHost NewHost(params (string Key, string Value)[] settings)
    {
        var host = new RotationHost(postgres, settings.ToDictionary(s => s.Key, s => s.Value));
        _hosts.Add(host);
        return host;
    }

    public void Dispose()
    {
        foreach (var h in _hosts) h.Dispose();
        GC.SuppressFinalize(this);
    }

    private static async Task<TokenResponse> Tokens(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    private static string Sha256(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();

    protected async Task Rotation_issues_a_new_opaque_token_keeps_the_response_shape_and_the_old_one_fails_after_the_grace()
    {
        var host = NewHost();
        var login = await host.LoginAsync(await host.ConfirmedParentAsync());
        Assert.True(login.RefreshToken.Length >= 43); // 256 bits base64url

        var response = await host.RefreshAsync(login.RefreshToken);
        var shape = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(["accessToken", "expiresIn", "refreshToken", "tokenType"], shape.EnumerateObject().Select(p => p.Name).Order().ToArray());
        Assert.Equal("Bearer", shape.GetProperty("tokenType").GetString());
        Assert.Equal(900, shape.GetProperty("expiresIn").GetInt64());
        var next = shape.GetProperty("refreshToken").GetString()!;
        Assert.NotEqual(login.RefreshToken, next);

        // The new access token works.
        Assert.Equal(HttpStatusCode.OK, (await host.Authorized(shape.GetProperty("accessToken").GetString()!).GetAsync("/api/v1/auth/me")).StatusCode);

        host.Clock.Advance(PastGrace);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(login.RefreshToken)).StatusCode);
    }

    protected async Task Garbage_blank_and_oversized_tokens_are_401()
    {
        var host = NewHost();
        foreach (var bad in new[] { "", "not-a-token", new string('x', 5000) })
            Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(bad)).StatusCode);
    }

    protected async Task Twenty_parallel_refreshes_with_one_token_yield_one_winner_and_never_two_live_families()
    {
        var host = NewHost();
        var email = await host.ConfirmedParentAsync();
        var login = await host.LoginAsync(email);

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => host.RefreshAsync(login.RefreshToken))));
        var ok = responses.Where(r => r.StatusCode == HttpStatusCode.OK).ToList();
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Unauthorized, r.StatusCode.ToString()));
        Assert.InRange(ok.Count, 1, 2); // the winner, plus at most one grace sibling

        var rows = await host.WithDbAsync(db => db.RefreshTokens.AsNoTracking().ToListAsync());
        Assert.Single(rows.Select(r => r.FamilyId).Distinct());        // a login is the only thing that starts a family
        var root = rows.Single(r => r.ParentId is null);
        Assert.Equal(ok.Count, rows.Count(r => r.ParentId == root.Id)); // every 200 corresponds to exactly one stored successor
        Assert.NotNull(root.UsedAt);
    }

    protected async Task Reuse_after_the_grace_revokes_the_whole_family_including_the_successor()
    {
        var host = NewHost();
        var login = await host.LoginAsync(await host.ConfirmedParentAsync());
        var next = await Tokens(await host.RefreshAsync(login.RefreshToken));

        host.Clock.Advance(PastGrace);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(login.RefreshToken)).StatusCode); // reuse = theft signal
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(next.RefreshToken)).StatusCode);  // the successor died with the family
        Assert.All(await host.WithDbAsync(db => db.RefreshTokens.AsNoTracking().ToListAsync()), r => Assert.NotNull(r.RevokedAt));
    }

    protected async Task Grace_replay_works_once_then_a_second_replay_revokes_the_family()
    {
        var host = NewHost();
        var login = await host.LoginAsync(await host.ConfirmedParentAsync());
        var first = await Tokens(await host.RefreshAsync(login.RefreshToken));
        var sibling = await Tokens(await host.RefreshAsync(login.RefreshToken)); // inside the 20 s window
        Assert.NotEqual(first.RefreshToken, sibling.RefreshToken);

        // Both successors are live and hang off the same parent; using either one is a normal rotation.
        var rows = await host.WithDbAsync(db => db.RefreshTokens.AsNoTracking().ToListAsync());
        Assert.Equal(2, rows.Count(r => r.ParentId == rows.Single(x => x.ParentId is null).Id));
        Assert.Single(rows.Select(r => r.FamilyId).Distinct());

        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(login.RefreshToken)).StatusCode); // second replay: reuse
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(first.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(sibling.RefreshToken)).StatusCode);
    }

    protected async Task Logout_revokes_the_refresh_tokens_of_every_family()
    {
        var host = NewHost();
        var email = await host.ConfirmedParentAsync();
        var a = await host.LoginAsync(email);
        var b = await host.LoginAsync(email); // second device = second family
        Assert.Equal(HttpStatusCode.NoContent, (await host.Authorized(a.AccessToken).PostAsync("/api/v1/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(a.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(b.RefreshToken)).StatusCode);
        Assert.All(await host.WithDbAsync(db => db.RefreshTokens.AsNoTracking().ToListAsync()), r => Assert.NotNull(r.RevokedAt));
    }

    protected async Task Password_reset_revokes_all_refresh_tokens()
    {
        var host = NewHost();
        var email = await host.ConfirmedParentAsync();
        var login = await host.LoginAsync(email);
        var anon = host.CreateClient();
        await anon.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
        var code = System.Text.RegularExpressions.Regex.Match(host.Emails.Sent.Last(m => m.Subject.StartsWith("Reset", StringComparison.Ordinal)).Body, @"code: (\S+)").Groups[1].Value;
        Assert.Equal(HttpStatusCode.NoContent, (await anon.PostAsJsonAsync("/api/v1/auth/reset-password", new { email, code, newPassword = "A-brand-new-passphrase1" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(login.RefreshToken)).StatusCode);
        Assert.All(await host.WithDbAsync(db => db.RefreshTokens.AsNoTracking().ToListAsync()), r => Assert.NotNull(r.RevokedAt));
    }

    protected async Task Deletion_request_revokes_all_refresh_tokens()
    {
        var host = NewHost();
        var login = await host.LoginAsync(await host.ConfirmedParentAsync());
        var other = await host.LoginAsync((await host.WithDbAsync(db => db.Users.Select(u => u.Email!).SingleAsync())));
        Assert.Equal(HttpStatusCode.Accepted, (await host.Authorized(login.AccessToken).PostAsJsonAsync("/api/v1/family/delete", new { password = RotationHost.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(login.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(other.RefreshToken)).StatusCode);
    }

    protected async Task A_security_stamp_change_alone_invalidates_stored_tokens()
    {
        var host = NewHost();
        var email = await host.ConfirmedParentAsync();
        var login = await host.LoginAsync(email);
        using (var scope = host.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FamilyAccount>>();
            await users.UpdateSecurityStampAsync((await users.FindByEmailAsync(email))!); // any other path that rotates the stamp
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(login.RefreshToken)).StatusCode);
    }

    protected async Task Account_purge_deletes_the_users_refresh_tokens()
    {
        var host = NewHost();
        var email = await host.ConfirmedParentAsync();
        var login = await host.LoginAsync(email);
        await Tokens(await host.RefreshAsync(login.RefreshToken));
        Assert.Equal(HttpStatusCode.Accepted, (await host.Authorized(login.AccessToken).PostAsJsonAsync("/api/v1/family/delete", new { password = RotationHost.Password })).StatusCode);
        using var scope = host.Services.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AccountPurger>().PurgeAsync(DateTimeOffset.UtcNow.AddDays(31)));
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<IdentityDb>().RefreshTokens.CountAsync());
    }

    protected async Task An_expired_token_is_rejected_and_each_rotation_slides_the_expiry()
    {
        var host = NewHost();
        var login = await host.LoginAsync(await host.ConfirmedParentAsync());
        host.Clock.Advance(TimeSpan.FromDays(29));
        var next = await Tokens(await host.RefreshAsync(login.RefreshToken)); // 29 days later: still valid, and gets a fresh 30 days
        host.Clock.Advance(TimeSpan.FromDays(29));
        var again = await Tokens(await host.RefreshAsync(next.RefreshToken));  // would be 58 days after login: sliding window
        host.Clock.Advance(TimeSpan.FromDays(31));
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(again.RefreshToken)).StatusCode);
    }

    protected async Task Only_the_hash_is_stored_never_the_raw_token()
    {
        var host = NewHost();
        var login = await host.LoginAsync(await host.ConfirmedParentAsync());
        var next = await Tokens(await host.RefreshAsync(login.RefreshToken));
        var rows = await host.WithDbAsync(db => db.RefreshTokens.AsNoTracking().ToListAsync());
        Assert.Equal(2, rows.Count);
        foreach (var raw in new[] { login.RefreshToken, next.RefreshToken })
        {
            Assert.Contains(rows, r => r.TokenHash == Sha256(raw));
            Assert.DoesNotContain(rows, r => JsonSerializer.Serialize(r).Contains(raw, StringComparison.Ordinal));
        }
    }

    protected async Task Purge_removes_rows_expired_or_revoked_beyond_retention_and_keeps_the_rest()
    {
        var host = NewHost();
        var login = await host.LoginAsync(await host.ConfirmedParentAsync());
        var now = DateTime.UtcNow;
        var userId = (await host.WithDbAsync(db => db.RefreshTokens.SingleAsync())).UserId;
        Guid oldExpired = Guid.NewGuid(), oldRevoked = Guid.NewGuid(), recentExpired = Guid.NewGuid();
        await host.WithDbAsync(async db =>
        {
            RefreshToken Row(Guid id, DateTime expires, DateTime? revoked) => new()
            {
                Id = id, FamilyId = Guid.NewGuid(), UserId = userId, TokenHash = Sha256(id.ToString()), SecurityStamp = "s",
                CreatedAt = now.AddDays(-40), ExpiresAt = expires, RevokedAt = revoked,
            };
            db.RefreshTokens.AddRange(Row(oldExpired, now.AddDays(-8), null), Row(oldRevoked, now.AddDays(30), now.AddDays(-8)), Row(recentExpired, now.AddDays(-2), null));
            await db.SaveChangesAsync();
            return 0;
        });
        using var scope = host.Services.CreateScope();
        Assert.Equal(2, await scope.ServiceProvider.GetRequiredService<RefreshTokenService>().PurgeAsync(DateTimeOffset.UtcNow));
        var left = (await host.WithDbAsync(db => db.RefreshTokens.Select(t => t.Id).ToListAsync()));
        Assert.Equal(2, left.Count);
        Assert.Contains(recentExpired, left);
        Assert.Equal(HttpStatusCode.OK, (await host.RefreshAsync(login.RefreshToken)).StatusCode); // the live token survived
    }

    // ---- legacy stateless tickets (Identity:LegacyRefreshTickets) ----

    private static async Task<string> LegacyTicketAsync(RotationHost host, string email, TimeSpan? lifetime = null)
    {
        using var scope = host.Services.CreateScope();
        var user = (await scope.ServiceProvider.GetRequiredService<UserManager<FamilyAccount>>().FindByEmailAsync(email))!;
        var principal = await scope.ServiceProvider.GetRequiredService<SignInManager<FamilyAccount>>().CreateUserPrincipalAsync(user);
        var options = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>().Get(IdentityConstants.BearerScheme);
        var props = new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow + (lifetime ?? TimeSpan.FromDays(10)) };
        return options.RefreshTokenProtector.Protect(new AuthenticationTicket(principal, props, IdentityConstants.BearerScheme));
    }

    protected async Task Legacy_ticket_is_exchanged_once_when_the_flag_is_on_and_never_again()
    {
        var host = NewHost(); // default: on
        var email = await host.ConfirmedParentAsync();
        var ticket = await LegacyTicketAsync(host, email);

        var swapped = await Tokens(await host.RefreshAsync(ticket));
        Assert.NotEqual(ticket, swapped.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, (await host.RefreshAsync(swapped.RefreshToken)).StatusCode); // now a normal stored token

        host.Clock.Advance(PastGrace);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(ticket)).StatusCode); // the old ticket is spent; presenting it again is reuse
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(swapped.RefreshToken)).StatusCode); // ...and ends the family
    }

    protected async Task Legacy_ticket_refused_when_the_flag_is_off_expired_after_the_cutoff_or_stamp_is_stale()
    {
        var off = NewHost(("Identity:LegacyRefreshTickets", "false"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await off.RefreshAsync(await LegacyTicketAsync(off, await off.ConfirmedParentAsync()))).StatusCode);

        var cutoff = NewHost(("Identity:LegacyRefreshTicketsUntil", DateTimeOffset.UtcNow.AddDays(-1).ToString("O")));
        Assert.Equal(HttpStatusCode.Unauthorized, (await cutoff.RefreshAsync(await LegacyTicketAsync(cutoff, await cutoff.ConfirmedParentAsync()))).StatusCode);

        var on = NewHost();
        var email = await on.ConfirmedParentAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await on.RefreshAsync(await LegacyTicketAsync(on, email, TimeSpan.FromSeconds(-5)))).StatusCode); // expired ticket
        var stale = await LegacyTicketAsync(on, email);
        using (var scope = on.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FamilyAccount>>();
            await users.UpdateSecurityStampAsync((await users.FindByEmailAsync(email))!);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await on.RefreshAsync(stale)).StatusCode);
    }

    // ---- review fixes: sign-in gate on refresh, purge of used rows, unique-only adoption fallback, family cap ----

    private static async Task Mutate(RotationHost host, string email, Func<UserManager<FamilyAccount>, FamilyAccount, Task> change)
    {
        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<FamilyAccount>>();
        await change(users, (await users.FindByEmailAsync(email))!);
    }

    protected async Task Refresh_is_refused_and_the_family_revoked_when_the_account_is_locked_out()
    {
        var host = NewHost();
        var email = await host.ConfirmedParentAsync();
        var login = await host.LoginAsync(email);
        await Mutate(host, email, async (u, user) => Assert.True((await u.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddHours(1))).Succeeded));
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(login.RefreshToken)).StatusCode);
        Assert.All(await host.WithDbAsync(db => db.RefreshTokens.AsNoTracking().ToListAsync()), r => Assert.NotNull(r.RevokedAt));
        await Mutate(host, email, async (u, user) => await u.SetLockoutEndDateAsync(user, null)); // lifting the lockout does not resurrect the family
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(login.RefreshToken)).StatusCode);
    }

    protected async Task Refresh_is_refused_and_the_family_revoked_when_the_email_is_no_longer_confirmed()
    {
        var host = NewHost();
        var email = await host.ConfirmedParentAsync();
        var login = await host.LoginAsync(email);
        await Mutate(host, email, async (u, user) => { user.EmailConfirmed = false; Assert.True((await u.UpdateAsync(user)).Succeeded); });
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(login.RefreshToken)).StatusCode);
        Assert.All(await host.WithDbAsync(db => db.RefreshTokens.AsNoTracking().ToListAsync()), r => Assert.NotNull(r.RevokedAt));
    }

    protected async Task Refresh_is_refused_when_the_account_no_longer_exists()
    {
        var host = NewHost();
        var email = await host.ConfirmedParentAsync();
        var login = await host.LoginAsync(email);
        await Mutate(host, email, async (u, user) => Assert.True((await u.DeleteAsync(user)).Succeeded));
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(login.RefreshToken)).StatusCode);
    }

    protected async Task A_legacy_ticket_of_a_locked_out_or_unconfirmed_account_is_not_exchanged()
    {
        var host = NewHost();
        var email = await host.ConfirmedParentAsync();
        var ticket = await LegacyTicketAsync(host, email);
        await Mutate(host, email, async (u, user) => await u.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddHours(1)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(ticket)).StatusCode);
        Assert.Equal(0, await host.WithDbAsync(db => db.RefreshTokens.CountAsync()));

        var other = NewHost();
        var email2 = await other.ConfirmedParentAsync();
        var ticket2 = await LegacyTicketAsync(other, email2);
        await Mutate(other, email2, async (u, user) => { user.EmailConfirmed = false; await u.UpdateAsync(user); });
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.RefreshAsync(ticket2)).StatusCode);
        Assert.Equal(0, await other.WithDbAsync(db => db.RefreshTokens.CountAsync()));
    }

    protected async Task Purge_also_removes_used_rows_beyond_retention_but_keeps_recently_used_and_live_rows()
    {
        var host = NewHost();
        var login = await host.LoginAsync(await host.ConfirmedParentAsync());
        var userId = (await host.WithDbAsync(db => db.RefreshTokens.SingleAsync())).UserId;
        var now = DateTime.UtcNow;
        Guid oldUsed = Guid.NewGuid(), recentUsed = Guid.NewGuid(), live = Guid.NewGuid();
        await host.WithDbAsync(async db =>
        {
            RefreshToken Row(Guid id, DateTime? used) => new()
            {
                Id = id, FamilyId = Guid.NewGuid(), UserId = userId, TokenHash = Sha256(id.ToString()), SecurityStamp = "s",
                CreatedAt = now.AddDays(-20), ExpiresAt = now.AddDays(10), UsedAt = used,
            };
            db.RefreshTokens.AddRange(Row(oldUsed, now.AddDays(-8)), Row(recentUsed, now.AddDays(-2)), Row(live, null));
            await db.SaveChangesAsync();
            return 0;
        });
        using var scope = host.Services.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<RefreshTokenService>().PurgeAsync(DateTimeOffset.UtcNow));
        var left = await host.WithDbAsync(db => db.RefreshTokens.Select(t => t.Id).ToListAsync());
        Assert.DoesNotContain(oldUsed, left);
        Assert.Contains(recentUsed, left);
        Assert.Contains(live, left);
        Assert.Equal(HttpStatusCode.OK, (await host.RefreshAsync(login.RefreshToken)).StatusCode);
    }

    protected async Task Active_families_per_user_are_capped_and_the_least_recently_rotated_is_revoked()
    {
        var host = NewHost(("Identity:MaxRefreshFamilies", "3"));
        var email = await host.ConfirmedParentAsync();
        var logins = new List<TokenResponse>();
        for (var i = 0; i < 3; i++) { logins.Add(await host.LoginAsync(email)); host.Clock.Advance(TimeSpan.FromSeconds(1)); }
        var rotated = await Tokens(await host.RefreshAsync(logins[0].RefreshToken)); // family 0 is now the most recently used
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        var fourth = await host.LoginAsync(email);                                    // exceeds 3: evicts family 1
        var live = await host.WithDbAsync(async db => (await db.RefreshTokens.AsNoTracking().Where(t => t.RevokedAt == null).ToListAsync()).Select(t => t.FamilyId).Distinct().Count());
        Assert.Equal(3, live);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.RefreshAsync(logins[1].RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.RefreshAsync(rotated.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.RefreshAsync(logins[2].RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.RefreshAsync(fourth.RefreshToken)).StatusCode);
    }
}

/// <summary>SQLite-only: needs an EF interceptor on the host database.</summary>
public sealed class RefreshAdoptionFailureTests : IDisposable
{
    private sealed class ThrowWhenArmed(Exception ex) : Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor
    {
        public volatile bool Armed;
        public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> SavingChangesAsync(
            Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData eventData, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result, CancellationToken ct = default)
            => Armed ? throw ex : base.SavingChangesAsync(eventData, result, ct);
    }

    private readonly List<RotationHost> _hosts = [];
    public void Dispose() { foreach (var h in _hosts) h.Dispose(); }

    [Fact] // a database error that is not a unique violation must not be reported as a lost race (client keeps its token, sees a 5xx/exception)
    public async Task A_non_unique_database_error_during_legacy_adoption_is_not_swallowed()
    {
        var interceptor = new ThrowWhenArmed(new DbUpdateException("boom", new InvalidOperationException("disk full")));
        var host = new RotationHost { Interceptor = interceptor };
        _hosts.Add(host);
        var email = await host.ConfirmedParentAsync();
        var ticket = await LegacyTicketForAsync(host, email);
        interceptor.Armed = true;
        HttpStatusCode? status = null;
        try { status = (await host.RefreshAsync(ticket)).StatusCode; } catch (Exception) { /* TestServer surfaces unhandled exceptions */ }
        Assert.True(status is null or HttpStatusCode.InternalServerError, status?.ToString());
        interceptor.Armed = false;
        Assert.Equal(0, await host.WithDbAsync(db => db.RefreshTokens.CountAsync()));
        Assert.Equal(HttpStatusCode.OK, (await host.RefreshAsync(ticket)).StatusCode); // the ticket was not burned
    }

    private static async Task<string> LegacyTicketForAsync(RotationHost host, string email)
    {
        using var scope = host.Services.CreateScope();
        var user = (await scope.ServiceProvider.GetRequiredService<UserManager<FamilyAccount>>().FindByEmailAsync(email))!;
        var principal = await scope.ServiceProvider.GetRequiredService<SignInManager<FamilyAccount>>().CreateUserPrincipalAsync(user);
        var options = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>().Get(IdentityConstants.BearerScheme);
        return options.RefreshTokenProtector.Protect(new AuthenticationTicket(principal, new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddDays(10) }, IdentityConstants.BearerScheme));
    }
}

/// <summary>Runs on a SQLite file database (WAL), so parallel requests use real connections and transactions.</summary>
public sealed class RefreshRotationSqliteTests() : RefreshRotationCases(postgres: false)
{
    [Fact] public Task Rotation_issues_a_new_opaque_token_keeps_the_response_shape_and_the_old_one_fails_after_the_grace_sqlite() => Rotation_issues_a_new_opaque_token_keeps_the_response_shape_and_the_old_one_fails_after_the_grace();
    [Fact] public Task Garbage_blank_and_oversized_tokens_are_401_sqlite() => Garbage_blank_and_oversized_tokens_are_401();
    [Fact] public Task Twenty_parallel_refreshes_with_one_token_yield_one_winner_and_never_two_live_families_sqlite() => Twenty_parallel_refreshes_with_one_token_yield_one_winner_and_never_two_live_families();
    [Fact] public Task Reuse_after_the_grace_revokes_the_whole_family_including_the_successor_sqlite() => Reuse_after_the_grace_revokes_the_whole_family_including_the_successor();
    [Fact] public Task Grace_replay_works_once_then_a_second_replay_revokes_the_family_sqlite() => Grace_replay_works_once_then_a_second_replay_revokes_the_family();
    [Fact] public Task Logout_revokes_the_refresh_tokens_of_every_family_sqlite() => Logout_revokes_the_refresh_tokens_of_every_family();
    [Fact] public Task Password_reset_revokes_all_refresh_tokens_sqlite() => Password_reset_revokes_all_refresh_tokens();
    [Fact] public Task Deletion_request_revokes_all_refresh_tokens_sqlite() => Deletion_request_revokes_all_refresh_tokens();
    [Fact] public Task A_security_stamp_change_alone_invalidates_stored_tokens_sqlite() => A_security_stamp_change_alone_invalidates_stored_tokens();
    [Fact] public Task Account_purge_deletes_the_users_refresh_tokens_sqlite() => Account_purge_deletes_the_users_refresh_tokens();
    [Fact] public Task An_expired_token_is_rejected_and_each_rotation_slides_the_expiry_sqlite() => An_expired_token_is_rejected_and_each_rotation_slides_the_expiry();
    [Fact] public Task Only_the_hash_is_stored_never_the_raw_token_sqlite() => Only_the_hash_is_stored_never_the_raw_token();
    [Fact] public Task Purge_removes_rows_expired_or_revoked_beyond_retention_and_keeps_the_rest_sqlite() => Purge_removes_rows_expired_or_revoked_beyond_retention_and_keeps_the_rest();
    [Fact] public Task Legacy_ticket_is_exchanged_once_when_the_flag_is_on_and_never_again_sqlite() => Legacy_ticket_is_exchanged_once_when_the_flag_is_on_and_never_again();
    [Fact] public Task Legacy_ticket_refused_when_the_flag_is_off_expired_after_the_cutoff_or_stamp_is_stale_sqlite() => Legacy_ticket_refused_when_the_flag_is_off_expired_after_the_cutoff_or_stamp_is_stale();
    [Fact] public Task Refresh_is_refused_and_the_family_revoked_when_the_account_is_locked_out_sqlite() => Refresh_is_refused_and_the_family_revoked_when_the_account_is_locked_out();
    [Fact] public Task Refresh_is_refused_and_the_family_revoked_when_the_email_is_no_longer_confirmed_sqlite() => Refresh_is_refused_and_the_family_revoked_when_the_email_is_no_longer_confirmed();
    [Fact] public Task Refresh_is_refused_when_the_account_no_longer_exists_sqlite() => Refresh_is_refused_when_the_account_no_longer_exists();
    [Fact] public Task A_legacy_ticket_of_a_locked_out_or_unconfirmed_account_is_not_exchanged_sqlite() => A_legacy_ticket_of_a_locked_out_or_unconfirmed_account_is_not_exchanged();
    [Fact] public Task Purge_also_removes_used_rows_beyond_retention_but_keeps_recently_used_and_live_rows_sqlite() => Purge_also_removes_used_rows_beyond_retention_but_keeps_recently_used_and_live_rows();
    [Fact] public Task Active_families_per_user_are_capped_and_the_least_recently_rotated_is_revoked_sqlite() => Active_families_per_user_are_capped_and_the_least_recently_rotated_is_revoked();
}

/// <summary>The same cases on real PostgreSQL 16 (conditional UPDATE under READ COMMITTED, timestamptz, the real migration). Skipped without LE_TEST_PG.</summary>
public sealed class RefreshRotationPostgresTests() : RefreshRotationCases(postgres: true)
{
    [PgFact] public Task Rotation_issues_a_new_opaque_token_keeps_the_response_shape_and_the_old_one_fails_after_the_grace_postgres() => Rotation_issues_a_new_opaque_token_keeps_the_response_shape_and_the_old_one_fails_after_the_grace();
    [PgFact] public Task Garbage_blank_and_oversized_tokens_are_401_postgres() => Garbage_blank_and_oversized_tokens_are_401();
    [PgFact] public Task Twenty_parallel_refreshes_with_one_token_yield_one_winner_and_never_two_live_families_postgres() => Twenty_parallel_refreshes_with_one_token_yield_one_winner_and_never_two_live_families();
    [PgFact] public Task Reuse_after_the_grace_revokes_the_whole_family_including_the_successor_postgres() => Reuse_after_the_grace_revokes_the_whole_family_including_the_successor();
    [PgFact] public Task Grace_replay_works_once_then_a_second_replay_revokes_the_family_postgres() => Grace_replay_works_once_then_a_second_replay_revokes_the_family();
    [PgFact] public Task Logout_revokes_the_refresh_tokens_of_every_family_postgres() => Logout_revokes_the_refresh_tokens_of_every_family();
    [PgFact] public Task Password_reset_revokes_all_refresh_tokens_postgres() => Password_reset_revokes_all_refresh_tokens();
    [PgFact] public Task Deletion_request_revokes_all_refresh_tokens_postgres() => Deletion_request_revokes_all_refresh_tokens();
    [PgFact] public Task A_security_stamp_change_alone_invalidates_stored_tokens_postgres() => A_security_stamp_change_alone_invalidates_stored_tokens();
    [PgFact] public Task Account_purge_deletes_the_users_refresh_tokens_postgres() => Account_purge_deletes_the_users_refresh_tokens();
    [PgFact] public Task An_expired_token_is_rejected_and_each_rotation_slides_the_expiry_postgres() => An_expired_token_is_rejected_and_each_rotation_slides_the_expiry();
    [PgFact] public Task Only_the_hash_is_stored_never_the_raw_token_postgres() => Only_the_hash_is_stored_never_the_raw_token();
    [PgFact] public Task Purge_removes_rows_expired_or_revoked_beyond_retention_and_keeps_the_rest_postgres() => Purge_removes_rows_expired_or_revoked_beyond_retention_and_keeps_the_rest();
    [PgFact] public Task Legacy_ticket_is_exchanged_once_when_the_flag_is_on_and_never_again_postgres() => Legacy_ticket_is_exchanged_once_when_the_flag_is_on_and_never_again();
    [PgFact] public Task Legacy_ticket_refused_when_the_flag_is_off_expired_after_the_cutoff_or_stamp_is_stale_postgres() => Legacy_ticket_refused_when_the_flag_is_off_expired_after_the_cutoff_or_stamp_is_stale();
    [PgFact] public Task Refresh_is_refused_and_the_family_revoked_when_the_account_is_locked_out_postgres() => Refresh_is_refused_and_the_family_revoked_when_the_account_is_locked_out();
    [PgFact] public Task Refresh_is_refused_and_the_family_revoked_when_the_email_is_no_longer_confirmed_postgres() => Refresh_is_refused_and_the_family_revoked_when_the_email_is_no_longer_confirmed();
    [PgFact] public Task Refresh_is_refused_when_the_account_no_longer_exists_postgres() => Refresh_is_refused_when_the_account_no_longer_exists();
    [PgFact] public Task A_legacy_ticket_of_a_locked_out_or_unconfirmed_account_is_not_exchanged_postgres() => A_legacy_ticket_of_a_locked_out_or_unconfirmed_account_is_not_exchanged();
    [PgFact] public Task Purge_also_removes_used_rows_beyond_retention_but_keeps_recently_used_and_live_rows_postgres() => Purge_also_removes_used_rows_beyond_retention_but_keeps_recently_used_and_live_rows();
    [PgFact] public Task Active_families_per_user_are_capped_and_the_least_recently_rotated_is_revoked_postgres() => Active_families_per_user_are_capped_and_the_least_recently_rotated_is_revoked();
}
