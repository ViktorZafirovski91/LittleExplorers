using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Email;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace LittleExplorers.Billing.Tests;

public sealed class CapturingEmailSender : IEmailSender
{
    public System.Collections.Concurrent.ConcurrentQueue<(string To, string Subject, string Body)> Sent { get; } = new();

    public Task SendAsync(string recipient, string subject, string body, CancellationToken ct = default)
    {
        Sent.Enqueue((recipient, subject, body));
        return Task.CompletedTask;
    }
}

public sealed record TokenResponse(string AccessToken, string RefreshToken);

/// <summary>The full host with Identity and Billing on one in-memory SQLite database; the profile limit is Billing's plan-based one.</summary>
public sealed class BillingApiFactory : WebApplicationFactory<Program>
{
    private const string Password = "Correct-Horse-Battery9";
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    public CapturingEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        _connection.Open();
        builder.UseSetting("ConnectionStrings:Identity", "Host=unused");
        builder.UseSetting("Identity:DefaultProfileLimit", "9"); // must be ignored: Billing decides
        builder.UseSetting("Identity:AuthRequestsPerMinute", "100000");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<IdentityDb>>();
            services.RemoveAll<IdentityDb>();
            services.AddDbContext<IdentityDb>(o => o.UseSqlite(_connection));
            services.RemoveAll<DbContextOptions<BillingDb>>();
            services.RemoveAll<BillingDb>();
            services.AddDbContext<BillingDb>(o => o.UseSqlite(_connection));
            services.RemoveAll<IEmailSender>();
            services.RemoveAll<IHostedService>(); // no background work against the shared test connection
            services.AddSingleton<IEmailSender>(Emails);
            using var scope = services.BuildServiceProvider().CreateScope();
            scope.ServiceProvider.GetRequiredService<IdentityDb>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<BillingDb>().GetService<IRelationalDatabaseCreator>().CreateTables();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }

    /// <summary>Registers, confirms the email and signs in. Returns an authorised client and the family id.</summary>
    public async Task<(HttpClient Client, Guid FamilyId)> SignedInParentAsync()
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
        return (client, Guid.Parse(userId));
    }

    /// <summary>Inserts an active, unexpiring web entitlement, as a provider adapter would later.</summary>
    public async Task GivePlanAsync(Guid familyId, EntitlementPlan plan)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingDb>();
        var now = DateTime.UtcNow;
        db.Entitlements.Add(new Entitlement
        {
            Id = Guid.NewGuid(), FamilyId = familyId, Plan = plan, Source = EntitlementSource.Web, Status = EntitlementState.Active,
            StartsAt = now.AddDays(-1), ExpiresAt = null, ProviderReference = "opaque-provider-ref-" + Guid.NewGuid().ToString("N"), CreatedAt = now, UpdatedAt = now,
        });
        await db.SaveChangesAsync();
    }

    public static object Profile(string name) => new
    {
        displayName = name, avatar = "fox", ageBand = "5-7", appLanguage = "mk", learningLanguage = "en",
    };
}
