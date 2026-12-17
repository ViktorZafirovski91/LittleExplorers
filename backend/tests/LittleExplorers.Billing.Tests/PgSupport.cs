using System.Net.Http.Headers;
using System.Net.Http.Json;
using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LittleExplorers.Billing.Tests;

/// <summary>Skipped unless LE_TEST_PG holds an Npgsql connection string to a scratch PostgreSQL 16 (databases named le_f06_* are created and dropped).</summary>
public sealed class PgFactAttribute : FactAttribute
{
    public PgFactAttribute() { if (PgScratch.Admin.Length == 0) Skip = "LE_TEST_PG not set (no PostgreSQL)"; }
}

/// <summary>A scratch PostgreSQL database created on demand and dropped on dispose.</summary>
public sealed class PgScratch : IDisposable
{
    public static string Admin { get; } = Environment.GetEnvironmentVariable("LE_TEST_PG") ?? "";

    public string Name { get; } = "le_f06_" + Guid.NewGuid().ToString("N")[..10];
    public string ConnectionString => new NpgsqlConnectionStringBuilder(Admin) { Database = Name }.ConnectionString;

    public PgScratch()
    {
        using var c = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(Admin) { Database = "postgres" }.ConnectionString);
        c.Open();
        using var cmd = new NpgsqlCommand($"CREATE DATABASE {Name}", c);
        cmd.ExecuteNonQuery();
    }

    public BillingDb Billing() => new(new DbContextOptionsBuilder<BillingDb>().UseNpgsql(ConnectionString).Options);

    /// <summary>Applies the real migration chains of Identity, Content and Billing (one database, one schema each).</summary>
    public async Task MigrateAllAsync()
    {
        await using (var i = new IdentityDb(new DbContextOptionsBuilder<IdentityDb>().UseNpgsql(ConnectionString).Options)) await i.Database.MigrateAsync();
        await using (var c = new ContentDb(new DbContextOptionsBuilder<ContentDb>().UseNpgsql(ConnectionString).Options)) await c.Database.MigrateAsync();
        await using var b = Billing();
        await b.Database.MigrateAsync();
    }

    public void Dispose()
    {
        NpgsqlConnection.ClearAllPools();
        using var c = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(Admin) { Database = "postgres" }.ConnectionString);
        c.Open();
        using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS {Name} WITH (FORCE)", c);
        cmd.ExecuteNonQuery();
    }
}

/// <summary>The full host (Identity, Content, Billing) on one real PostgreSQL database with migrated schemas and a bootstrapped Admin.</summary>
public sealed class PgHostFactory : WebApplicationFactory<Program>
{
    public const string Password = "Correct-Horse-Battery9";
    public const string AdminEmail = "admin@example.test";
    private readonly PgScratch _db = new();
    private readonly bool _migrated;

    public PgHostFactory()
    {
        _db.MigrateAllAsync().GetAwaiter().GetResult();
        _migrated = true;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (!_migrated) throw new InvalidOperationException("Database not migrated.");
        builder.UseSetting("ConnectionStrings:Identity", _db.ConnectionString);
        builder.UseSetting("Identity:AuthRequestsPerMinute", "100000");
        builder.UseSetting("Identity:BootstrapAdmin:Email", AdminEmail);
        builder.UseSetting("Identity:BootstrapAdmin:Password", Password);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _db.Dispose();
    }

    public async Task<HttpClient> LoginAsync(string email)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        response.EnsureSuccessStatusCode();
        var tokens = await response.Content.ReadFromJsonAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    public Task<HttpClient> AdminAsync() => LoginAsync(AdminEmail);

    public async Task<HttpClient> StaffAsync(string name, string role)
    {
        var admin = await AdminAsync();
        var email = $"{name}@example.test";
        (await admin.PostAsJsonAsync("/api/v1/admin/staff", new { email, password = Password, roles = new[] { role } })).EnsureSuccessStatusCode();
        return await LoginAsync(email);
    }

    /// <summary>A confirmed parent account (created directly, as the other suites do) and a signed-in client.</summary>
    public async Task<(HttpClient Client, Guid FamilyId)> ParentAsync()
    {
        var id = Guid.NewGuid();
        var email = $"parent-{id:N}@example.test";
        using (var scope = Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FamilyAccount>>();
            var account = new FamilyAccount { Id = id, UserName = email, Email = email, EmailConfirmed = true, CreatedAt = DateTimeOffset.UtcNow };
            Assert.True((await users.CreateAsync(account, Password)).Succeeded);
        }
        return (await LoginAsync(email), id);
    }
}
