using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using LittleExplorers.Modules.Identity;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Email;
using LittleExplorers.Modules.Identity.Services;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace LittleExplorers.Identity.Tests;

public sealed class CountingEqualizer : IPasswordTimingEqualizer
{
    private int _calls;
    public int Calls { get => Volatile.Read(ref _calls); set => Volatile.Write(ref _calls, value); }
    public void Spend(string? password) => Interlocked.Increment(ref _calls);
}

/// <summary>QA F01 round 2: D4 (timing), D5 (password guessing), D8 (production email check), D11 (no-store, body caps).</summary>
public sealed class QaF01HardeningTests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    private const string Base = "/api/v1";

    private (HttpClient Client, CountingEqualizer Timing) Counting(Dictionary<string, string?>? settings = null)
    {
        var timing = new CountingEqualizer();
        var host = factory.WithWebHostBuilder(b =>
        {
            foreach (var (k, v) in settings ?? []) b.UseSetting(k, v);
            b.ConfigureServices(s =>
            {
                s.RemoveAll<IPasswordTimingEqualizer>();
                s.AddSingleton<IPasswordTimingEqualizer>(timing);
            });
        });
        return (host.CreateClient(), timing);
    }

    // ---- D4: the work an unknown / unconfirmed / locked / existing account would skip is replaced by a dummy hash ----

    [Fact]
    public async Task Login_spends_dummy_hash_work_for_unknown_unconfirmed_and_locked_accounts_but_not_for_a_real_check()
    {
        var (client, timing) = Counting();
        async Task<HttpStatusCode> Login(string email, string pw) => (await client.PostAsJsonAsync($"{Base}/auth/login", new { email, password = pw })).StatusCode;

        Assert.Equal(HttpStatusCode.Unauthorized, await Login(IdentityApiFactory.NewEmail(), IdentityApiFactory.Password));
        Assert.Equal(1, timing.Calls); // unknown email

        var unconfirmed = IdentityApiFactory.NewEmail();
        (await client.PostAsJsonAsync($"{Base}/auth/register", new { email = unconfirmed, password = IdentityApiFactory.Password, acceptTerms = true, policyVersion = "v1" })).EnsureSuccessStatusCode();
        timing.Calls = 0;
        Assert.Equal(HttpStatusCode.Unauthorized, await Login(unconfirmed, IdentityApiFactory.Password));
        Assert.Equal(1, timing.Calls); // unconfirmed

        var (_, email) = await factory.SignedInParentAsync();
        timing.Calls = 0;
        Assert.Equal(HttpStatusCode.Unauthorized, await Login(email, "Wrong-password-1"));
        Assert.Equal(0, timing.Calls); // real hash check already costs the time
        for (var i = 0; i < 4; i++) await Login(email, "Wrong-password-1");
        timing.Calls = 0;
        Assert.Equal(HttpStatusCode.Unauthorized, await Login(email, IdentityApiFactory.Password)); // locked out
        Assert.Equal(1, timing.Calls);
    }

    [Fact]
    public async Task Register_does_the_same_hash_work_for_an_existing_email_and_answers_identically()
    {
        var (client, timing) = Counting();
        var email = IdentityApiFactory.NewEmail();
        var body = new { email, password = IdentityApiFactory.Password, acceptTerms = true, policyVersion = "v1" };
        var first = await client.PostAsJsonAsync($"{Base}/auth/register", body);
        Assert.Equal(0, timing.Calls); // a new account hashes for real
        var second = await client.PostAsJsonAsync($"{Base}/auth/register", body);
        Assert.Equal(1, timing.Calls);
        Assert.Equal(first.StatusCode, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
    }

    // ---- D5: password re-check endpoints share the sign-in lockout and have a per-account rate limit ----

    [Fact]
    public async Task Delete_account_locks_after_repeated_wrong_passwords_and_does_not_delete()
    {
        var (client, email) = await factory.SignedInParentAsync();
        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"{Base}/family/delete", new { password = "Wrong-password-" + i })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync($"{Base}/family/delete", new { password = "Wrong-password-4" })).StatusCode); // the 5th failure locks
        // Locked: even the right password is refused now, and sign-in shares the lock.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync($"{Base}/family/delete", new { password = IdentityApiFactory.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsJsonAsync($"{Base}/auth/login", new { email, password = IdentityApiFactory.Password })).StatusCode);
        var status = await client.GetFromJsonAsync<AccountStatus>($"{Base}/account/status");
        Assert.False(status!.DeletionPending);
    }

    [Fact]
    public async Task Changing_the_pin_with_a_wrong_password_counts_toward_the_account_lockout()
    {
        var (client, _) = await factory.SignedInParentAsync();
        await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234" });
        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "7777", currentPassword = "Wrong-password-" + i })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "7777", currentPassword = "Wrong-password-4" })).StatusCode); // 5th failure locks
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "7777", currentPassword = IdentityApiFactory.Password })).StatusCode);
    }

    [Fact]
    public async Task Password_recheck_endpoints_have_a_per_account_rate_limit()
    {
        var host = factory.WithWebHostBuilder(b => b.UseSetting("Identity:SensitiveRequestsPerMinute", "3"));
        async Task<HttpClient> Parent()
        {
            var (c, _) = await factory.SignedInParentAsync();
            var h = host.CreateClient();
            h.DefaultRequestHeaders.Authorization = c.DefaultRequestHeaders.Authorization; // same signing keys (shared data protection in tests)
            return h;
        }
        var a = await Parent();
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++) codes.Add((await a.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234" })).StatusCode);
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.TooManyRequests], codes);
        var b = await Parent(); // another account is not affected by A's bucket
        Assert.Equal(HttpStatusCode.NoContent, (await b.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234" })).StatusCode);
    }

    // ---- D8: production refuses to start without an email provider ----

    private sealed class Env(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static IHostedService Check(string environment, bool withSender)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new Env(environment));
        services.AddLogging();
        var config = new ConfigurationBuilder().Build();
        services.AddSingleton<IConfiguration>(config);
        services.AddIdentityModule(config);
        if (withSender) services.AddScoped<IEmailSender, CapturingEmailSender>();
        return services.BuildServiceProvider().GetServices<IHostedService>().Single(h => h is EmailProviderStartupCheck);
    }

    [Fact]
    public async Task Production_without_an_email_provider_fails_at_startup_with_a_clear_message()
    {
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => Check("Production", withSender: false).StartAsync(default));
        Assert.Contains("No email provider is configured", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_with_a_provider_and_development_without_one_start()
    {
        await Check("Production", withSender: true).StartAsync(default);
        await Check("Development", withSender: false).StartAsync(default);
    }

    // ---- D11: no-store on account responses, explicit body caps ----

    [Fact]
    public async Task Account_responses_are_no_store()
    {
        var (client, email) = await factory.SignedInParentAsync();
        var anon = factory.CreateClient();
        var responses = new[]
        {
            await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = IdentityApiFactory.Password }), // token response
            await anon.PostAsJsonAsync($"{Base}/auth/login", new { email, password = "nope" }),                       // failure
            await anon.GetAsync($"{Base}/auth/me"),                                                                  // 401 from the auth middleware
            await client.GetAsync($"{Base}/auth/me"),
            await client.GetAsync($"{Base}/family/export"),
            await client.GetAsync($"{Base}/account/status"),
            await client.GetAsync($"{Base}/profiles"),
            await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234" }),
        };
        foreach (var r in responses)
        {
            Assert.True(r.Headers.CacheControl?.NoStore == true, $"{r.RequestMessage!.RequestUri!.AbsolutePath} {(int)r.StatusCode} lacks Cache-Control: no-store");
        }
        Assert.Null((await factory.CreateClient().GetAsync($"{Base}/")).Headers.CacheControl); // only account paths
    }

    [Fact]
    public void Every_auth_family_and_profile_write_endpoint_has_the_64_KB_body_cap()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => Regex.IsMatch(e.RoutePattern.RawText ?? "", "^/api/v1/(auth|family|profiles)"))
            .Where(e => e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Any(m => m is "POST" or "PUT"))
            .ToList();
        Assert.True(endpoints.Count >= 8);
        foreach (var e in endpoints)
            Assert.Equal(64 * 1024, e.Metadata.GetMetadata<IRequestSizeLimitMetadata>()?.MaxRequestBodySize);
    }

    // ---- review follow-ups: PIN reset by password while the PIN is locked; real 413 behaviour of the body cap ----

    private async Task<HttpClient> ParentWithLockedPinAsync()
    {
        var (client, _) = await factory.SignedInParentAsync();
        await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234" });
        for (var i = 0; i < 5; i++) await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "0000" });
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "1234" })).StatusCode);
        return client;
    }

    [Fact]
    public async Task Locked_pin_can_be_reset_with_the_account_password_and_that_clears_the_pin_lock()
    {
        var client = await ParentWithLockedPinAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "9876", currentPassword = IdentityApiFactory.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "9876" })).StatusCode);
    }

    [Fact]
    public async Task Locked_pin_still_refuses_a_change_authenticated_with_the_current_pin()
    {
        var client = await ParentWithLockedPinAsync();
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "9876", currentPin = "1234" })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "1234" })).StatusCode); // unchanged
    }

    [Fact]
    public async Task Wrong_password_with_the_correct_pin_is_refused_and_counts_once_on_the_password_lockout_only()
    {
        var (client, _) = await factory.SignedInParentAsync();
        await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234" });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "9876", currentPassword = "Wrong-password-1", currentPin = "1234" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "1234" })).StatusCode); // PIN unchanged
        // Four more wrong passwords (5 in total) lock the account; the correct PIN does not rescue the 5th.
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "9876", currentPassword = "Wrong-password-" + i, currentPin = "1234" })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "9876", currentPassword = "Wrong-password-x", currentPin = "1234" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "1234" })).StatusCode); // PIN never changed
    }

    [Fact]
    public async Task Pin_failure_count_is_not_incremented_by_a_wrong_password_request()
    {
        var (client, _) = await factory.SignedInParentAsync();
        await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234" });
        for (var i = 0; i < 3; i++)
            await client.PutAsJsonAsync($"{Base}/family/pin", new { pin = "9876", currentPassword = "Wrong-password-" + i, currentPin = "0000" });
        // 4 wrong PIN guesses on /verify would lock at the 5th only if the three above did not count against the PIN.
        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "0000" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"{Base}/family/pin/verify", new { pin = "1234" })).StatusCode);
    }

    [Fact]
    public async Task Oversized_bodies_are_rejected_with_413_on_login_pin_and_profiles()
    {
        // Real Kestrel: the in-memory TestServer does not enforce request-size limits.
        using var kestrel = new KestrelIdentityFactory();
        _ = kestrel.CreateClient(); // starts both hosts
        var (parent, email) = await kestrel.SignedInParentAsync();
        using var http = new HttpClient { BaseAddress = kestrel.BaseAddress };
        http.DefaultRequestHeaders.Authorization = parent.DefaultRequestHeaders.Authorization;
        var big = new string('a', 70 * 1024);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await http.PostAsJsonAsync($"{Base}/auth/login", new { email, password = big })).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await http.PutAsJsonAsync($"{Base}/family/pin", new { pin = "1234", currentPassword = big })).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await http.PostAsJsonAsync($"{Base}/profiles", Json.Profile(big))).StatusCode);
        // Control: a normal-sized request on the same listener is not rejected.
        Assert.Equal(HttpStatusCode.Created, (await http.PostAsJsonAsync($"{Base}/profiles", Json.Profile())).StatusCode);
    }

    [Fact]
    public async Task A_realistic_maximum_profile_payload_is_far_below_the_cap_and_accepted()
    {
        var (client, _) = await factory.SignedInParentAsync();
        var name = new string('Ж', 20); // DisplayNameMax, multi-byte
        var body = System.Text.Json.JsonSerializer.Serialize(Json.Profile(name));
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(body) < 1024);
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(body) < 64 * 1024 / 32);
        var res = await client.PostAsJsonAsync($"{Base}/profiles", Json.Profile(name));
        Assert.NotEqual(HttpStatusCode.RequestEntityTooLarge, res.StatusCode);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }

    private sealed record AccountStatus(bool DeletionPending);
}
