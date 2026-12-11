using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Email;
using LittleExplorers.Modules.Identity.Services;
using LittleExplorers.Modules.Learning.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LittleExplorers.Identity.Tests;

public sealed class CapturingEmailSender : IEmailSender
{
    public ConcurrentQueue<(string To, string Subject, string Body)> Sent { get; } = new();

    public Task SendAsync(string recipient, string subject, string body, CancellationToken ct = default)
    {
        Sent.Enqueue((recipient, subject, body));
        return Task.CompletedTask;
    }
}

public sealed class IdentityApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    public CapturingEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseSetting("ConnectionStrings:Identity", "Host=unused");
        builder.UseSetting("Identity:DefaultProfileLimit", "2");
        builder.UseSetting("Identity:AuthRequestsPerMinute", "100000");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<IdentityDb>>();
            services.RemoveAll<IdentityDb>();
            services.AddDbContext<IdentityDb>(o => o.UseSqlite(_connection));
            // Profile deletion and the account purge also erase Learning data, so Learning shares the test database.
            services.RemoveAll<DbContextOptions<LearningDb>>();
            services.RemoveAll<LearningDb>();
            services.AddDbContext<LearningDb>(o => o.UseSqlite(_connection));
            // These suites test the configured profile limit; Billing's plan-based limit has its own suite and no Billing database here.
            services.Replace(ServiceDescriptor.Scoped<LittleExplorers.SharedKernel.IProfileLimitProvider, LittleExplorers.Modules.Identity.Services.ConfiguredProfileLimitProvider>());
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            using var scope = services.BuildServiceProvider().CreateScope();
            scope.ServiceProvider.GetRequiredService<IdentityDb>().Database.EnsureCreated();
            // WithWebHostBuilder re-runs this on the same connection, so the Learning tables may already exist.
            try { scope.ServiceProvider.GetRequiredService<LearningDb>().GetService<IRelationalDatabaseCreator>().CreateTables(); }
            catch (SqliteException e) when (e.Message.Contains("already exists", StringComparison.Ordinal)) { /* created by the first host */ }
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }

    public const string Password = "Correct-Horse-Battery9";

    public static string NewEmail() => $"parent-{Guid.NewGuid():N}@example.test";

    /// <summary>Registers, confirms the email and signs in. Returns an authorised client and the account id.</summary>
    public async Task<(HttpClient Client, string Email)> SignedInParentAsync(string? email = null)
    {
        email ??= NewEmail();
        var client = CreateClient();
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { email, password = Password, acceptTerms = true, policyVersion = "2026-12" });
        reg.EnsureSuccessStatusCode();
        var mail = Emails.Sent.Last(m => m.To == email && m.Subject.StartsWith("Confirm", StringComparison.Ordinal));
        var userId = Regex.Match(mail.Body, @"userId: (\S+)").Groups[1].Value;
        var code = Regex.Match(mail.Body, @"code: (\S+)").Groups[1].Value;
        (await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new { userId, code })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        login.EnsureSuccessStatusCode();
        var tokens = await login.Content.ReadFromJsonAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return (client, email);
    }
}

public sealed record TokenResponse(string AccessToken, string RefreshToken);

public static class Json
{
    public static object Profile(string name = "Sunny", string ageBand = "5-7") => new
    {
        displayName = name, avatar = "fox", ageBand, appLanguage = "mk", learningLanguage = "en",
    };
}
