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
using Npgsql;

namespace LittleExplorers.Identity.Tests;

/// <summary>Skipped unless LE_TEST_PG holds an Npgsql connection string to a scratch PostgreSQL 16 (databases named le_rot_* are created and dropped).</summary>
public sealed class PgFactAttribute : FactAttribute
{
    public PgFactAttribute() { if (RotationHost.PgAdmin.Length == 0) Skip = "LE_TEST_PG not set (no PostgreSQL)"; }
}

/// <summary>System time plus an adjustable offset, so tests can move past the 20 s grace or the 30-day expiry without sleeping.</summary>
public sealed class OffsetClock : TimeProvider
{
    private long _offsetTicks;
    public void Advance(TimeSpan by) => Interlocked.Add(ref _offsetTicks, by.Ticks);
    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + TimeSpan.FromTicks(Interlocked.Read(ref _offsetTicks));
}

/// <summary>
/// A real, per-connection database host (SQLite file in WAL mode, or a migrated scratch PostgreSQL): the single shared in-memory
/// connection of <see cref="IdentityApiFactory"/> cannot exercise parallel requests or real transactions.
/// </summary>
public sealed class RotationHost : WebApplicationFactory<Program>
{
    public static string PgAdmin { get; } = Environment.GetEnvironmentVariable("LE_TEST_PG") ?? "";

    private readonly bool _postgres;
    private readonly Dictionary<string, string> _settings;
    private readonly string _sqlitePath = Path.Combine(Path.GetTempPath(), $"le_rot_{Guid.NewGuid():N}.db");
    private readonly string _pgName = "le_rot_" + Guid.NewGuid().ToString("N")[..10];

    public OffsetClock Clock { get; } = new();
    /// <summary>Optional EF interceptor attached to the IdentityDb of the SQLite variant (set before the first request).</summary>
    public Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor? Interceptor { get; set; }
    public CapturingEmailSender Emails { get; } = new();

    public RotationHost(bool postgres = false, Dictionary<string, string>? settings = null)
    {
        _postgres = postgres;
        _settings = settings ?? [];
        if (postgres) CreatePgDatabase();
    }

    private string PgConnection => new NpgsqlConnectionStringBuilder(PgAdmin) { Database = _pgName }.ConnectionString;
    private string SqliteConnection => $"Data Source={_sqlitePath};Pooling=False";

    private static NpgsqlConnection AdminConnection()
    {
        var c = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(PgAdmin) { Database = "postgres" }.ConnectionString);
        c.Open();
        return c;
    }

    private void CreatePgDatabase()
    {
        using (var c = AdminConnection()) new NpgsqlCommand($"CREATE DATABASE {_pgName}", c).ExecuteNonQuery();
        using var db = new IdentityDb(new DbContextOptionsBuilder<IdentityDb>().UseNpgsql(PgConnection).Options);
        db.Database.Migrate(); // the real migration chain, so the new table is proven on PostgreSQL
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseSetting("ConnectionStrings:Identity", _postgres ? PgConnection : "Host=unused");
        builder.UseSetting("Identity:DefaultProfileLimit", "2");
        builder.UseSetting("Identity:AuthRequestsPerMinute", "100000");
        foreach (var (key, value) in _settings) builder.UseSetting(key, value);
        builder.ConfigureServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            services.Replace(ServiceDescriptor.Scoped<LittleExplorers.SharedKernel.IProfileLimitProvider, LittleExplorers.Modules.Identity.Services.ConfiguredProfileLimitProvider>());
            if (_postgres) return;
            services.RemoveAll<DbContextOptions<IdentityDb>>();
            services.RemoveAll<IdentityDb>();
            services.AddDbContext<IdentityDb>(o =>
            {
                o.UseSqlite(SqliteConnection);
                if (Interceptor is not null) o.AddInterceptors(Interceptor);
            });
            services.RemoveAll<DbContextOptions<LearningDb>>();
            services.RemoveAll<LearningDb>();
            services.AddDbContext<LearningDb>(o => o.UseSqlite(SqliteConnection));
            if (File.Exists(_sqlitePath)) return;
            using var scope = services.BuildServiceProvider().CreateScope();
            var identity = scope.ServiceProvider.GetRequiredService<IdentityDb>();
            identity.Database.EnsureCreated();
            identity.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;"); // readers do not block the single writer
            scope.ServiceProvider.GetRequiredService<LearningDb>().GetService<IRelationalDatabaseCreator>().CreateTables();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        NpgsqlConnection.ClearAllPools();
        foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_sqlitePath) + "*")) File.Delete(f);
        if (!_postgres) return;
        using var c = AdminConnection();
        new NpgsqlCommand($"DROP DATABASE IF EXISTS {_pgName} WITH (FORCE)", c).ExecuteNonQuery();
    }

    public const string Password = IdentityApiFactory.Password;

    /// <summary>Registers, confirms and returns the account (no sign-in).</summary>
    public async Task<string> ConfirmedParentAsync()
    {
        var email = IdentityApiFactory.NewEmail();
        var client = CreateClient();
        (await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = Password, acceptTerms = true, policyVersion = "2026-12" })).EnsureSuccessStatusCode();
        var mail = Emails.Sent.Last(m => m.To == email && m.Subject.StartsWith("Confirm", StringComparison.Ordinal));
        var userId = Regex.Match(mail.Body, @"userId: (\S+)").Groups[1].Value;
        var code = Regex.Match(mail.Body, @"code: (\S+)").Groups[1].Value;
        (await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new { userId, code })).EnsureSuccessStatusCode();
        return email;
    }

    public async Task<TokenResponse> LoginAsync(string email)
    {
        var response = await CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    public Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        CreateClient().PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

    public HttpClient Authorized(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    public async Task<T> WithDbAsync<T>(Func<IdentityDb, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<IdentityDb>());
    }
}
