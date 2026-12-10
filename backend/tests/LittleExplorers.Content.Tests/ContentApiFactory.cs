using System.Net.Http.Headers;
using System.Net.Http.Json;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Domain;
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

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly Dictionary<string, string> _settings;

    public ContentApiFactory() : this([]) { }

    /// <summary>Extra configuration, e.g. <c>Content:Reports:RequireSignedIn</c>.</summary>
    public ContentApiFactory(Dictionary<string, string> settings) => _settings = settings;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseSetting("ConnectionStrings:Identity", "Host=unused");
        builder.UseSetting("Identity:AuthRequestsPerMinute", "100000");
        builder.UseSetting("Identity:BootstrapAdmin:Email", AdminEmail);
        builder.UseSetting("Identity:BootstrapAdmin:Password", Password);
        builder.UseSetting("Content:Reports:PerMinute", "100000");
        builder.UseSetting("Content:Reports:PerDay", "100000");
        foreach (var (key, value) in _settings) builder.UseSetting(key, value);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<IdentityDb>>();
            services.RemoveAll<IdentityDb>();
            services.AddDbContext<IdentityDb>(o => o.UseSqlite(_connection));
            services.RemoveAll<DbContextOptions<ContentDb>>();
            services.RemoveAll<ContentDb>();
            services.AddDbContext<ContentDb>(o => o.UseSqlite(_connection));
            using var scope = services.BuildServiceProvider().CreateScope();
            scope.ServiceProvider.GetRequiredService<IdentityDb>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<ContentDb>().GetService<IRelationalDatabaseCreator>().CreateTables();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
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
    public async Task<HttpClient> ParentAsync(string name = "parent")
    {
        var email = $"{name}@example.test";
        using (var scope = Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FamilyAccount>>();
            var account = new FamilyAccount { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true, CreatedAt = DateTimeOffset.UtcNow };
            Assert.True((await users.CreateAsync(account, Password)).Succeeded);
        }
        return await LoginAsync(email);
    }

    /// <summary>A second, independent ContentDb on the same database, to simulate two editors at once.</summary>
    public ContentDb NewContentDb() => new(new DbContextOptionsBuilder<ContentDb>().UseSqlite(_connection).Options);

    private sealed record Tokens(string AccessToken, string RefreshToken);
}
