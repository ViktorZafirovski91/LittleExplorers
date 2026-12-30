using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LittleExplorers.Modules.Learning.Data;
using LittleExplorers.Modules.Learning.Domain;
using LittleExplorers.Modules.Learning.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Learning.Tests;

/// <summary>Fixes after the independent F04 QA (D1 concurrent ingestion, D2 rate limit, D3 premium favourites).</summary>
public sealed class QaFixTests(LearningApiFactory factory) : IClassFixture<LearningApiFactory>
{
    private const string Api = "/api/v1/learning/profiles";

    private Guid FamilyOfProfile(Guid profile)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<LittleExplorers.Modules.Identity.Data.IdentityDb>()
            .ChildProfiles.Where(p => p.Id == profile).Select(p => p.FamilyId).Single();
    }

    [Fact] // D3: a free family cannot favourite a locked question; a premium family and a free question are fine
    public async Task Locked_premium_question_cannot_be_favourited_without_entitlement()
    {
        var locked = Guid.NewGuid();
        factory.PremiumQuestions[locked] = true;
        var free = await factory.SignedInParentAsync();
        var profile = await LearningApiFactory.CreateProfileAsync(free);

        Assert.Equal(HttpStatusCode.Forbidden, (await free.PutAsync($"{Api}/{profile}/favorites/{locked}", null)).StatusCode);
        Assert.Equal(0, (await free.GetFromJsonAsync<JsonElement>($"{Api}/{profile}/favorites")).GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await free.PutAsync($"{Api}/{profile}/favorites/{Guid.NewGuid()}", null)).StatusCode);

        var paid = await factory.SignedInParentAsync();
        var paidProfile = await LearningApiFactory.CreateProfileAsync(paid);
        factory.PremiumFamilies[FamilyOfProfile(paidProfile)] = true;
        Assert.Equal(HttpStatusCode.NoContent, (await paid.PutAsync($"{Api}/{paidProfile}/favorites/{locked}", null)).StatusCode);
    }

    private sealed class FileDb : IDisposable
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"le-learning-{Guid.NewGuid():N}.db");
        public FileDb() { using var db = New(); db.GetService<IRelationalDatabaseCreator>().CreateTables(); }
        public LearningDb New() => new(new DbContextOptionsBuilder<LearningDb>().UseSqlite($"Data Source={_path}").Options);
        public void Dispose() { SqliteConnection.ClearAllPools(); File.Delete(_path); }
    }

    private static ValidEvent Open(Guid q) => new(Guid.NewGuid(), EventTypes.QuestionOpened, q, "mk", DateTime.UtcNow.AddSeconds(-5), null, null, null, null);

    [Fact] // D1: real concurrent writers with independent contexts: every event stored once, the aggregate counts exactly those
    public async Task Parallel_recorders_lose_no_events_and_count_each_once()
    {
        using var file = new FileDb();
        var profile = Guid.NewGuid();
        var q = Guid.NewGuid();
        const int n = 30;
        var results = await Task.WhenAll(Enumerable.Range(0, n).Select(async _ =>
        {
            using var db = file.New();
            return await new ProgressRecorder(db).RecordAsync(profile, [Open(q)], DateTime.UtcNow, CancellationToken.None);
        }));
        Assert.Equal(n, results.Sum(r => r.Accepted));
        using var check = file.New();
        Assert.Equal(n, await check.ProgressEvents.CountAsync(e => e.ProfileId == profile));
        var row = await check.QuestionProgress.SingleAsync(p => p.ProfileId == profile);
        Assert.Equal(n, row.OpenCount);
        Assert.Equal(n, row.Version);
    }

    [Fact] // D1: the same event posted in parallel is stored and counted once
    public async Task Parallel_recorders_of_one_event_count_it_once()
    {
        using var file = new FileDb();
        var profile = Guid.NewGuid();
        var ev = Open(Guid.NewGuid());
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            using var db = file.New();
            return await new ProgressRecorder(db).RecordAsync(profile, [ev], DateTime.UtcNow, CancellationToken.None);
        }));
        Assert.Equal(1, results.Sum(r => r.Accepted));
        using var check = file.New();
        Assert.Equal(1, (await check.QuestionProgress.SingleAsync()).OpenCount);
    }
}

public sealed class LearningRateLimitTests(LimitedLearningApiFactory factory) : IClassFixture<LimitedLearningApiFactory>
{
    [Fact] // D2: the learning endpoints are rate limited per client address (429 after the budget)
    public async Task Learning_endpoints_answer_429_past_the_limit()
    {
        var c = await factory.SignedInParentAsync();
        var profile = await LearningApiFactory.CreateProfileAsync(c);
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 12; i++) codes.Add((await c.GetAsync($"/api/v1/learning/profiles/{profile}/favorites")).StatusCode);
        Assert.Equal(5, codes.Count(x => x == HttpStatusCode.OK));
        Assert.Contains(HttpStatusCode.TooManyRequests, codes);
        Assert.DoesNotContain(codes, x => (int)x >= 500);
    }
}

/// <summary>Skipped unless LE_TEST_PG holds an Npgsql connection string to a scratch PostgreSQL 16 (a database named le_f04_* is created and dropped).</summary>
public sealed class PgFactAttribute : FactAttribute
{
    public PgFactAttribute() { if (Environment.GetEnvironmentVariable("LE_TEST_PG") is null) Skip = "LE_TEST_PG not set (no PostgreSQL)"; }
}

/// <summary>D1 on the real provider: the QA repro was 40 parallel posts, 17 of them 500 (DbUpdateConcurrencyException).</summary>
public sealed class LearningPostgresTests : IDisposable
{
    private readonly string _admin = Environment.GetEnvironmentVariable("LE_TEST_PG") ?? "";
    private readonly string _dbName = "le_f04_" + Guid.NewGuid().ToString("N")[..10];

    private string Conn(string db) => new Npgsql.NpgsqlConnectionStringBuilder(_admin) { Database = db }.ConnectionString;
    private LearningDb New() => new(new DbContextOptionsBuilder<LearningDb>().UseNpgsql(Conn(_dbName)).Options);

    public void Dispose()
    {
        if (string.IsNullOrEmpty(_admin)) return;
        Npgsql.NpgsqlConnection.ClearAllPools();
        using var c = new Npgsql.NpgsqlConnection(Conn("postgres"));
        c.Open();
        using var cmd = new Npgsql.NpgsqlCommand($"DROP DATABASE IF EXISTS {_dbName} WITH (FORCE)", c);
        cmd.ExecuteNonQuery();
    }

    [PgFact]
    public async Task Forty_parallel_posts_for_one_question_lose_nothing_and_never_throw()
    {
        await using (var c = new Npgsql.NpgsqlConnection(Conn("postgres")))
        {
            await c.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand($"CREATE DATABASE {_dbName}", c);
            await cmd.ExecuteNonQueryAsync();
        }
        using (var db = New()) await db.Database.MigrateAsync();
        var profile = Guid.NewGuid();
        var q = Guid.NewGuid();
        const int n = 40;
        var outcomes = await Task.WhenAll(Enumerable.Range(0, n).Select(async _ =>
        {
            using var db = New();
            try { return (await new ProgressRecorder(db).RecordAsync(profile, [Open(q)], DateTime.UtcNow, CancellationToken.None)).Accepted; }
            catch (IngestionConflictException) { return 0; } // the endpoint answers 409 and the client resends
        }));
        using var check = New();
        var stored = await check.ProgressEvents.CountAsync(e => e.ProfileId == profile);
        Assert.Equal(outcomes.Sum(), stored); // every accepted event is stored, nothing else
        Assert.Equal(stored, (await check.QuestionProgress.SingleAsync()).OpenCount); // and counted exactly once
        Assert.True(stored >= n - 2, $"only {stored} of {n} got through"); // retries make a 409 rare, not routine
    }

    private static ValidEvent Open(Guid q) => new(Guid.NewGuid(), EventTypes.QuestionOpened, q, "mk", DateTime.UtcNow.AddSeconds(-5), null, null, null, null);
}
