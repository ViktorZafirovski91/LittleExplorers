using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using LittleExplorers.Modules.Content.Services;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Options = Microsoft.Extensions.Options.Options;

namespace LittleExplorers.Content.Tests;

/// <summary>Skipped unless LE_TEST_PG holds an Npgsql connection string to a scratch PostgreSQL 16 (it is dropped and recreated).</summary>
public sealed class PgFactAttribute : FactAttribute
{
    public PgFactAttribute() { if (Environment.GetEnvironmentVariable("LE_TEST_PG") is null) Skip = "LE_TEST_PG not set (no PostgreSQL)"; }
}

/// <summary>
/// F02-R8 on real PostgreSQL: the migrations, the partial unique index, SQL ordering/cap of the inbox list, the atomic collapse,
/// the status concurrency token and the note purge. These paths are provider-specific and never run on the SQLite suite.
/// </summary>
public sealed class ReportPostgresTests : IDisposable
{
    private readonly string _admin = Environment.GetEnvironmentVariable("LE_TEST_PG") ?? "";
    private readonly string _dbName = "le_r8_" + Guid.NewGuid().ToString("N")[..10];
    private Guid _q, _t;

    private ContentDb New() => new(new DbContextOptionsBuilder<ContentDb>()
        .UseNpgsql(new Npgsql.NpgsqlConnectionStringBuilder(_admin) { Database = _dbName }.ConnectionString).Options);

    private async Task InitAsync()
    {
        await using (var c = new Npgsql.NpgsqlConnection(new Npgsql.NpgsqlConnectionStringBuilder(_admin) { Database = "postgres" }.ConnectionString))
        {
            await c.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand($"CREATE DATABASE {_dbName}", c);
            await cmd.ExecuteNonQueryAsync();
        }
        using var db = New();
        await db.Database.MigrateAsync(); // proves the real migration chain applies on PostgreSQL
        var cat = new Category { Id = Guid.NewGuid(), Slug = "c" };
        _q = Guid.NewGuid(); _t = Guid.NewGuid();
        db.Categories.Add(cat);
        db.Questions.Add(new Question { Id = _q, CategoryId = cat.Id, CreatedAt = DateTimeOffset.UtcNow });
        db.QuestionTranslations.Add(new QuestionTranslation { Id = _t, QuestionId = _q, Locale = "mk", Revision = 1, UpdatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
    }

    public void Dispose()
    {
        if (string.IsNullOrEmpty(_admin)) return;
        Npgsql.NpgsqlConnection.ClearAllPools();
        using var c = new Npgsql.NpgsqlConnection(new Npgsql.NpgsqlConnectionStringBuilder(_admin) { Database = "postgres" }.ConnectionString);
        c.Open();
        using var cmd = new Npgsql.NpgsqlCommand($"DROP DATABASE IF EXISTS {_dbName} WITH (FORCE)", c);
        cmd.ExecuteNonQuery();
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }

    [PgFact]
    public async Task List_orders_newest_first_in_sql_applies_filters_and_caps_at_500()
    {
        await InitAsync();
        var baseTime = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using (var db = New())
        {
            for (var i = 0; i < 503; i++)
                db.ContentReports.Add(new ContentReport { Id = Guid.NewGuid(), QuestionId = _q, Locale = "mk", TranslationId = _t, RevisionAtReport = 1,
                    ReasonCode = "other", Note = "n" + i, ReportCount = 1, Status = ReportStatus.Open, CreatedAt = baseTime, LastReportedAt = baseTime.AddMinutes(i) });
            db.ContentReports.Add(new ContentReport { Id = Guid.NewGuid(), QuestionId = _q, Locale = "mk", TranslationId = _t, RevisionAtReport = 1,
                ReasonCode = "unclear", ReportCount = 1, Status = ReportStatus.Resolved, CreatedAt = baseTime, LastReportedAt = baseTime.AddDays(9), ResolvedAt = baseTime });
            await db.SaveChangesAsync();
        }
        using var q = New();
        var svc = new ReportService(q, TimeProvider.System);
        var all = (await svc.ListAsync(null, null, null)).Value!;
        Assert.Equal(500, all.Count);
        Assert.Equal("n502", all[0].Note);
        Assert.Equal(all.OrderByDescending(r => r.LastReportedAt).Select(r => r.Id), all.Select(r => r.Id));
        Assert.Equal("n3", all[^1].Note); // 503 rows, the 3 oldest dropped
        Assert.Single((await svc.ListAsync("resolved", null, null)).Value!);
        Assert.Single((await svc.ListAsync(null, null, "other")).Value!.Where(r => r.Note == "n10"));
        Assert.Empty((await svc.ListAsync(null, "en", null)).Value!);
    }

    [PgFact]
    public async Task Collapse_is_atomic_under_parallel_load_and_noted_reports_never_collapse()
    {
        await InitAsync();
        await Task.WhenAll(Enumerable.Range(0, 40).Select(async _ =>
        {
            using var db = New();
            Assert.True((await new ReportService(db, TimeProvider.System).SubmitAsync(_q, "wrong_fact", "mk", null, null, false)).Ok);
        }));
        using var check = New();
        var row = await check.ContentReports.AsNoTracking().SingleAsync();
        Assert.Equal(40, row.ReportCount);
        using var db2 = New();
        var svc = new ReportService(db2, TimeProvider.System);
        for (var i = 0; i < 7; i++) await svc.SubmitAsync(_q, "wrong_fact", "mk", null, "same note", true);
        Assert.Equal(5, await check.ContentReports.CountAsync(r => r.Note != null)); // cap of 5 open noted
    }

    [PgFact]
    public async Task Two_editors_cannot_both_close_one_report_and_resolve_needs_a_new_revision()
    {
        await InitAsync();
        using (var db = New()) Assert.True((await new ReportService(db, TimeProvider.System).SubmitAsync(_q, "unclear", "mk", null, null, false)).Ok);
        Guid id; using (var db = New()) id = (await db.ContentReports.SingleAsync()).Id;
        var who = new Actor(Guid.NewGuid(), "Ed", true);
        using (var db = New()) Assert.Equal(Failure.Conflict, (await new ReportService(db, TimeProvider.System).ResolveAsync(id, "x", who)).Failure);
        using (var db = New()) { var t = await db.QuestionTranslations.SingleAsync(); t.Revision = 2; await db.SaveChangesAsync(); }
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i =>
        {
            using var db = New();
            return await new ReportService(db, TimeProvider.System).ResolveAsync(id, "fixed " + i, who);
        }));
        Assert.Equal(1, results.Count(r => r.Ok));
        Assert.All(results.Where(r => !r.Ok), r => Assert.Equal(Failure.Conflict, r.Failure));
        using var check = New();
        Assert.Equal(1, await check.ContentReportEvents.CountAsync(e => e.Action == "resolved"));
        Assert.Equal(2, (await check.ContentReports.SingleAsync()).ResolutionRevision);
    }

    [PgFact]
    public async Task Purge_runs_on_postgres_at_the_12_month_boundary_and_keeps_counts()
    {
        await InitAsync();
        var now = new DateTimeOffset(2028, 5, 20, 8, 0, 0, TimeSpan.Zero);
        using (var db = New())
        {
            ContentReport R(string st, DateTimeOffset? at) => new() { Id = Guid.NewGuid(), QuestionId = _q, Locale = "mk", TranslationId = _t, RevisionAtReport = 1, ReasonCode = "other",
                Note = st + at, ReportCount = 4, Status = st, CreatedAt = now.AddYears(-3), LastReportedAt = now.AddYears(-3), ResolvedAt = at, ResolutionNote = "staff" };
            db.ContentReports.AddRange(R("resolved", now.AddMonths(-12)), R("rejected", now.AddMonths(-12).AddSeconds(-1)),
                R("resolved", now.AddMonths(-12).AddSeconds(1)), R("triaged", null), R("open", null));
            await db.SaveChangesAsync();
        }
        using (var db = New()) Assert.Equal(2, await new ReportNotePurger(db, Options.Create(new ReportOptions())).PurgeAsync(now));
        using var check = New();
        Assert.Equal(3, await check.ContentReports.CountAsync(r => r.Note != null));
        Assert.Equal(5, await check.ContentReports.CountAsync(r => r.ReportCount == 4));
        Assert.Equal(2, await check.ContentReports.CountAsync(r => r.Note == null && r.ResolutionNote == "staff"));
    }
}
