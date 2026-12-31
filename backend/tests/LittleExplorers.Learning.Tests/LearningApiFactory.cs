using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Email;
using LittleExplorers.Modules.Learning.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LittleExplorers.Learning.Tests;

public sealed class CapturingEmailSender : IEmailSender
{
    public System.Collections.Concurrent.ConcurrentQueue<(string To, string Subject, string Body)> Sent { get; } = new();

    public Task SendAsync(string recipient, string subject, string body, CancellationToken ct = default)
    {
        Sent.Enqueue((recipient, subject, body));
        return Task.CompletedTask;
    }
}

internal sealed class FakeQuestionAccess(System.Collections.Concurrent.ConcurrentDictionary<Guid, bool> premium) : LittleExplorers.SharedKernel.IQuestionAccessReader
{
    public Task<bool> IsPremiumOnlyAsync(Guid questionId, CancellationToken ct = default) => Task.FromResult(premium.ContainsKey(questionId));
}

internal sealed class FakeEntitlements(System.Collections.Concurrent.ConcurrentDictionary<Guid, bool> families) : LittleExplorers.SharedKernel.IEntitlementReader
{
    public Task<bool> HasPremiumAsync(Guid familyId, CancellationToken ct = default) => Task.FromResult(families.ContainsKey(familyId));

    public async Task<LittleExplorers.SharedKernel.EffectiveEntitlement> GetAsync(Guid familyId, CancellationToken ct = default) =>
        await HasPremiumAsync(familyId, ct)
            ? new(LittleExplorers.SharedKernel.EntitlementPlan.Premium, "active", null, null, false)
            : LittleExplorers.SharedKernel.EffectiveEntitlement.Free;
}

/// <summary>Same host with a tiny request budget, for the 429 test.</summary>
public sealed class LimitedLearningApiFactory : LearningApiFactory
{
    protected override int RequestsPerMinute => 5;
}

public sealed record TokenResponse(string AccessToken, string RefreshToken);

public sealed record ProfileDto(Guid Id);

/// <summary>Hosts the API with Identity and Learning on one in-memory SQLite database.</summary>
public class LearningApiFactory : WebApplicationFactory<Program>
{
    public const string Password = "Correct-Horse-Battery9";
    public const int FavoriteLimit = 3;

    /// <summary>Requests per minute for the learning endpoints; high so the shared test address never trips it, the 429 test lowers it.</summary>
    protected virtual int RequestsPerMinute => 100000;

    /// <summary>Question ids that count as premium-only (stands in for the Content module).</summary>
    public System.Collections.Concurrent.ConcurrentDictionary<Guid, bool> PremiumQuestions { get; } = new();
    /// <summary>Family ids with a premium entitlement (stands in for Billing).</summary>
    public System.Collections.Concurrent.ConcurrentDictionary<Guid, bool> PremiumFamilies { get; } = new();

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    public CapturingEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        _connection.Open();
        builder.UseSetting("ConnectionStrings:Identity", "Host=unused");
        builder.UseSetting("Identity:DefaultProfileLimit", "3");
        builder.UseSetting("Identity:AuthRequestsPerMinute", "100000");
        builder.UseSetting("Learning:RequestsPerMinute", RequestsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Learning:MaxFavoritesPerProfile", FavoriteLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<IdentityDb>>();
            services.RemoveAll<IdentityDb>();
            services.AddDbContext<IdentityDb>(o => o.UseSqlite(_connection));
            services.RemoveAll<DbContextOptions<LearningDb>>();
            services.RemoveAll<LearningDb>();
            services.AddDbContext<LearningDb>(o => o.UseSqlite(_connection));
            // These suites test the configured profile limit; Billing's plan-based limit has its own suite and no Billing database here.
            services.Replace(ServiceDescriptor.Scoped<LittleExplorers.SharedKernel.IProfileLimitProvider, LittleExplorers.Modules.Identity.Services.ConfiguredProfileLimitProvider>());
            services.RemoveAll<LittleExplorers.SharedKernel.IQuestionAccessReader>();
            services.AddSingleton<LittleExplorers.SharedKernel.IQuestionAccessReader>(new FakeQuestionAccess(PremiumQuestions));
            services.RemoveAll<LittleExplorers.SharedKernel.IEntitlementReader>();
            services.AddSingleton<LittleExplorers.SharedKernel.IEntitlementReader>(new FakeEntitlements(PremiumFamilies));
            services.RemoveAll<IEmailSender>();
            services.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>(); // no background purges against the shared test connection
            services.AddSingleton<IEmailSender>(Emails);
            using var scope = services.BuildServiceProvider().CreateScope();
            scope.ServiceProvider.GetRequiredService<IdentityDb>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<LearningDb>().GetService<IRelationalDatabaseCreator>().CreateTables();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }

    /// <summary>Registers, confirms the email and signs in. Returns an authorised client.</summary>
    public async Task<HttpClient> SignedInParentAsync()
    {
        var email = $"parent-{Guid.NewGuid():N}@example.test";
        var client = CreateClient();
        (await client.PostAsJsonAsync("/api/v1/auth/register",
            new { email, password = Password, acceptTerms = true, policyVersion = "2026-12" })).EnsureSuccessStatusCode();
        var mail = Emails.Sent.Last(m => m.To == email && m.Subject.StartsWith("Confirm", StringComparison.Ordinal));
        var userId = Regex.Match(mail.Body, @"userId: (\S+)").Groups[1].Value;
        var code = Regex.Match(mail.Body, @"code: (\S+)").Groups[1].Value;
        (await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new { userId, code })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        login.EnsureSuccessStatusCode();
        var tokens = await login.Content.ReadFromJsonAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    public static async Task<Guid> CreateProfileAsync(HttpClient client, string ageBand = "8-10")
    {
        ArgumentNullException.ThrowIfNull(client);
        var res = await client.PostAsJsonAsync("/api/v1/profiles",
            new { displayName = "Sunny", avatar = "fox", ageBand, appLanguage = "mk", learningLanguage = "en" });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<ProfileDto>())!.Id;
    }
}
