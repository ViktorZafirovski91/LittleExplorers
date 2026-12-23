using System.Net.Http.Headers;
using System.Net.Http.Json;
using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Media.Data;
using LittleExplorers.Modules.Identity.Domain;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LittleExplorers.Content.Tests;

/// <summary>Hosts the API with Identity and Content on one in-memory SQLite database and a bootstrapped Admin.</summary>
public sealed class ContentApiFactory : WebApplicationFactory<Program>
{
    public const string Password = "Correct-Horse-Battery9";
    public const string AdminEmail = "admin@example.test";

    private readonly SqliteConnection _connection;
    private readonly string? _file;
    private readonly string _mediaFolder = Path.Combine(Path.GetTempPath(), $"le-media-{Guid.NewGuid():N}");
    private readonly Dictionary<string, string> _settings;

    /// <summary>
    /// Simulates a host without Billing (the dev setup): the SharedKernel stub is the entitlement reader again, so its config flags
    /// (<c>Learning:AllPremiumOpen</c>, <c>Entitlements:Stub:PremiumFamilyIds</c>) work. Set before the first client is created.
    /// </summary>
    public bool WithoutBilling { get; init; }

    /// <summary>Optional extra logger provider, e.g. to assert nothing sensitive is logged.</summary>
    public Microsoft.Extensions.Logging.ILoggerProvider? LogProvider { get; init; }

    public ContentApiFactory() : this([]) { }

    /// <summary>Extra configuration, e.g. <c>Content:Reports:RequireSignedIn</c>.</summary>
    public ContentApiFactory(Dictionary<string, string> settings) : this(settings, false) { }

    /// <summary>
    /// <paramref name="fileBacked"/> puts the database in a temp file so every request opens its own connection, as in
    /// production. The default single in-memory connection is shared by all requests and cannot run two transactions at
    /// once, so tests that fire truly concurrent writes need this.
    /// </summary>
    public ContentApiFactory(Dictionary<string, string> settings, bool fileBacked)
    {
        _settings = settings;
        if (fileBacked) _file = Path.Combine(Path.GetTempPath(), $"le-content-{Guid.NewGuid():N}.db");
        _connection = new SqliteConnection(_file is null ? "DataSource=:memory:" : $"Data Source={_file}");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseSetting("ConnectionStrings:Identity", "Host=unused");
        builder.UseSetting("Identity:AuthRequestsPerMinute", "100000");
        builder.UseSetting("Identity:BootstrapAdmin:Email", AdminEmail);
        builder.UseSetting("Identity:BootstrapAdmin:Password", Password);
        builder.UseSetting("Media:StoragePath", _mediaFolder);
        builder.UseSetting("Content:Reports:PerMinute", "100000");
        builder.UseSetting("Content:Reports:PerDay", "100000");
        foreach (var (key, value) in _settings) builder.UseSetting(key, value);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<IdentityDb>>();
            services.RemoveAll<IdentityDb>();
            services.AddDbContext<IdentityDb>(o => UseDb(o));
            services.RemoveAll<DbContextOptions<ContentDb>>();
            services.RemoveAll<ContentDb>();
            services.AddDbContext<ContentDb>(o => UseDb(o));
            services.RemoveAll<DbContextOptions<MediaDb>>();
            services.RemoveAll<MediaDb>();
            services.AddDbContext<MediaDb>(o => UseDb(o));
            services.RemoveAll<DbContextOptions<BillingDb>>();
            services.RemoveAll<BillingDb>();
            services.AddDbContext<BillingDb>(o => UseDb(o));
            if (LogProvider is not null) services.AddSingleton(LogProvider);
            if (WithoutBilling)
            {
                services.RemoveAll<IEntitlementReader>();
                services.AddSingleton<IEntitlementReader, StubEntitlementReader>();
            }
            using var scope = services.BuildServiceProvider().CreateScope();
            scope.ServiceProvider.GetRequiredService<IdentityDb>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<ContentDb>().GetService<IRelationalDatabaseCreator>().CreateTables();
            scope.ServiceProvider.GetRequiredService<BillingDb>().GetService<IRelationalDatabaseCreator>().CreateTables();
            scope.ServiceProvider.GetRequiredService<MediaDb>().GetService<IRelationalDatabaseCreator>().CreateTables();
        });
    }

    // In-memory: the one open connection (the database lives and dies with it). File: a connection per context.
    private void UseDb(DbContextOptionsBuilder o) { if (_file is null) o.UseSqlite(_connection); else o.UseSqlite(_connection.ConnectionString); }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        _connection.Dispose();
        if (Directory.Exists(_mediaFolder)) Directory.Delete(_mediaFolder, recursive: true);
        if (_file is null) return;
        SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }

    public async Task<HttpClient> LoginAsync(string email, string password = Password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var tokens = await response.Content.ReadFromJsonAsync<Tokens>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    public Task<HttpClient> AdminAsync() => LoginAsync(AdminEmail);

    /// <summary>Creates a staff account with the given roles (as the Admin) and returns a signed-in client.</summary>
    public async Task<HttpClient> StaffAsync(string name, params string[] roles)
    {
        var admin = await AdminAsync();
        var email = $"{name}@example.test";
        var created = await admin.PostAsJsonAsync("/api/v1/admin/staff", new { email, password = Password, roles });
        created.EnsureSuccessStatusCode();
        return await LoginAsync(email);
    }

    /// <summary>Creates a confirmed parent (non-staff) account directly and returns a signed-in client.</summary>
    public async Task<HttpClient> ParentAsync(string name = "parent", Guid? familyId = null)
    {
        var email = $"{name}@example.test";
        using (var scope = Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FamilyAccount>>();
            var account = new FamilyAccount { Id = familyId ?? Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true, CreatedAt = DateTimeOffset.UtcNow };
            Assert.True((await users.CreateAsync(account, Password)).Succeeded);
        }
        return await LoginAsync(email);
    }

    /// <summary>Seeds an entitlement row for a family through the Billing service (same audited path as production); null expiry = no end.</summary>
    public async Task<Guid> GrantAsync(Guid familyId, EntitlementPlan plan = EntitlementPlan.Premium, DateTime? expiresAt = null)
    {
        using var scope = Services.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<EntitlementChanges>()
            .GrantAsync(familyId, plan, EntitlementSource.Web, expiresAt, Actor.System);
        return row.Id;
    }

    public async Task RevokeAsync(Guid entitlementId)
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<EntitlementChanges>().RevokeAsync(entitlementId, Actor.System);
    }

    /// <summary>A second, independent ContentDb on the same database, to simulate two editors at once.</summary>
    public ContentDb NewContentDb() => new(new DbContextOptionsBuilder<ContentDb>().UseSqlite(_connection).Options);

    private sealed record Tokens(string AccessToken, string RefreshToken);
}
