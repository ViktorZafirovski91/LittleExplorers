using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LittleExplorers.Modules.Learning;
using LittleExplorers.Modules.Learning.Data;
using LittleExplorers.Modules.Learning.Domain;
using LittleExplorers.Modules.Learning.Services;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Learning.Tests;

/// <summary>F01-R6 / decision D6a: GET /family/export includes the family's own learning data (progress, favourites, events) and nothing of other families.</summary>
public sealed class ExportTests(LearningApiFactory factory) : IClassFixture<LearningApiFactory>
{
    private const string Api = "/api/v1/learning/profiles";
    private static readonly Guid Q1 = Guid.NewGuid();
    private static readonly Guid Q2 = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private static Dictionary<string, object?> Ev(string type, Guid q, Action<Dictionary<string, object?>>? tweak = null)
    {
        var e = new Dictionary<string, object?>
        {
            ["id"] = Guid.NewGuid(), ["type"] = type, ["questionId"] = q, ["language"] = "mk", ["occurredAt"] = DateTimeOffset.UtcNow.AddSeconds(-5),
        };
        tweak?.Invoke(e);
        return e;
    }

    private static JsonElement ProfileExport(string text, Guid profile) =>
        JsonDocument.Parse(text).RootElement.GetProperty("profiles").EnumerateArray()
            .Single(p => p.GetProperty("Id").GetGuid() == profile).GetProperty("Learning");

    [Fact]
    public async Task Export_contains_this_familys_learning_data_and_no_other_familys()
    {
        var mine = await factory.SignedInParentAsync();
        var myProfile = await LearningApiFactory.CreateProfileAsync(mine);
        var theirs = await factory.SignedInParentAsync();
        var theirProfile = await LearningApiFactory.CreateProfileAsync(theirs);

        await mine.PostAsJsonAsync($"{Api}/{myProfile}/events", new { events = new[] { Ev("question_opened", Q1, e => e["meaningfullyViewed"] = true), Ev("quiz_completed", Q1, e => { e["correct"] = 2; e["total"] = 3; }) } });
        await mine.PutAsync($"{Api}/{myProfile}/favorites/{Q2}", null);
        await theirs.PostAsJsonAsync($"{Api}/{theirProfile}/events", new { events = new[] { Ev("question_opened", Other) } });
        await theirs.PutAsync($"{Api}/{theirProfile}/favorites/{Other}", null);

        var res = await mine.GetAsync("/api/v1/family/export");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var text = await res.Content.ReadAsStringAsync();
        var learning = ProfileExport(text, myProfile);

        Assert.Equal(2, learning.GetProperty("Events").GetArrayLength());
        Assert.Equal(Q2, learning.GetProperty("Favorites")[0].GetProperty("QuestionId").GetGuid());
        var progress = learning.GetProperty("Progress")[0];
        Assert.Equal(Q1, progress.GetProperty("QuestionId").GetGuid());
        Assert.Equal(1, progress.GetProperty("OpenCount").GetInt32());
        Assert.Equal(2, progress.GetProperty("BestCorrect").GetInt32());
        Assert.False(learning.GetProperty("Truncated").GetBoolean());
        foreach (var flag in new[] { "ProgressTruncated", "FavoritesTruncated", "EventsTruncated" })
            Assert.False(learning.GetProperty(flag).GetBoolean());
        // nothing of the other family: not its profile id, not its question id
        Assert.DoesNotContain(theirProfile.ToString(), text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Other.ToString(), text, StringComparison.OrdinalIgnoreCase);
        // still no secrets, and no family id next to the learning rows
        Assert.DoesNotContain("hash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securitystamp", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Profile_without_learning_data_exports_empty_lists()
    {
        var c = await factory.SignedInParentAsync();
        var p = await LearningApiFactory.CreateProfileAsync(c);
        var learning = ProfileExport(await c.GetStringAsync("/api/v1/family/export"), p);
        Assert.Equal(0, learning.GetProperty("Progress").GetArrayLength());
        Assert.Equal(0, learning.GetProperty("Favorites").GetArrayLength());
        Assert.Equal(0, learning.GetProperty("Events").GetArrayLength());
        Assert.False(learning.GetProperty("Truncated").GetBoolean());
        foreach (var flag in new[] { "ProgressTruncated", "FavoritesTruncated", "EventsTruncated" })
            Assert.False(learning.GetProperty(flag).GetBoolean());
    }

    [Fact] // each list is capped, newest first, and the export says so
    public async Task Lists_are_capped_newest_first_and_flagged_truncated()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LearningDb>();
        var profile = Guid.NewGuid();
        var t0 = DateTime.UtcNow.AddHours(-1);
        for (var i = 0; i < 3; i++)
            db.ProgressEvents.Add(new ProgressEvent { Id = Guid.NewGuid(), ProfileId = profile, Type = EventTypes.QuestionOpened, QuestionId = Guid.NewGuid(), Language = "mk", OccurredAt = t0.AddMinutes(i), ReceivedAt = t0 });
        await db.SaveChangesAsync();

        Task<ProfileLearningExport> Export(int cap) => new LearningDataExporter(db, Options.Create(new LearningOptions { ExportMaxRowsPerList = cap }))
            .ExportAsync([profile]).ContinueWith(t => t.Result[profile], TaskScheduler.Default);

        var capped = await Export(2);
        Assert.True(capped.Truncated);
        Assert.True(capped.EventsTruncated);
        Assert.False(capped.ProgressTruncated); // only the list that was cut says so
        Assert.False(capped.FavoritesTruncated);
        Assert.Equal(2, capped.Events.Count);
        Assert.Equal(t0.AddMinutes(2), capped.Events[0].OccurredAt, TimeSpan.FromSeconds(1)); // newest first
        var exact = await Export(3);
        Assert.False(exact.Truncated);
        Assert.False(exact.EventsTruncated);
        Assert.Equal(3, exact.Events.Count);
    }
}

/// <summary>Same export query on the real provider (ordering, timestamps, cap). Skipped without LE_TEST_PG.</summary>
public sealed class ExportPostgresTests : IDisposable
{
    private readonly string _admin = Environment.GetEnvironmentVariable("LE_TEST_PG") ?? "";
    private readonly string _dbName = "le_f01x_" + Guid.NewGuid().ToString("N")[..10];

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
    public async Task Export_returns_only_the_requested_profiles_and_caps_newest_first()
    {
        await using (var c = new Npgsql.NpgsqlConnection(Conn("postgres")))
        {
            await c.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand($"CREATE DATABASE {_dbName}", c);
            await cmd.ExecuteNonQueryAsync();
        }
        using (var m = New()) await m.Database.MigrateAsync();
        var mine = Guid.NewGuid();
        var other = Guid.NewGuid();
        var t0 = DateTime.UtcNow.AddHours(-1);
        using (var db = New())
        {
            foreach (var (p, n) in new[] { (mine, 3), (other, 2) })
                for (var i = 0; i < n; i++)
                {
                    var q = Guid.NewGuid();
                    db.ProgressEvents.Add(new ProgressEvent { Id = Guid.NewGuid(), ProfileId = p, Type = EventTypes.QuestionOpened, QuestionId = q, Language = "en", OccurredAt = t0.AddMinutes(i), ReceivedAt = t0 });
                    db.Favorites.Add(new Favorite { ProfileId = p, QuestionId = q, AddedAt = t0.AddMinutes(i) });
                    db.QuestionProgress.Add(new QuestionProgress { ProfileId = p, QuestionId = q, OpenCount = 1, LastOpenedAt = t0.AddMinutes(i) });
                }
            await db.SaveChangesAsync();
        }
        using var read = New();
        var result = await new LearningDataExporter(read, Options.Create(new LearningOptions { ExportMaxRowsPerList = 2 })).ExportAsync([mine]);
        Assert.Single(result);
        var e = result[mine];
        Assert.True(e.Truncated);
        Assert.True(e.ProgressTruncated && e.FavoritesTruncated && e.EventsTruncated);
        Assert.Equal(2, e.Events.Count);
        Assert.Equal(2, e.Favorites.Count);
        Assert.Equal(2, e.Progress.Count);
        Assert.True(e.Events[0].OccurredAt > e.Events[1].OccurredAt);
        var all = await new LearningDataExporter(read, Options.Create(new LearningOptions())).ExportAsync([mine, other, Guid.NewGuid()]);
        Assert.Equal(3, all.Count);
        Assert.Equal(3, all[mine].Events.Count);
        Assert.Equal(2, all[other].Events.Count);
    }
}
