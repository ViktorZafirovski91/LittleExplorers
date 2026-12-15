using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using LittleExplorers.Modules.Content.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Options = Microsoft.Extensions.Options.Options;

namespace LittleExplorers.Content.Tests;

/// <summary>
/// Independent QA cases for F02-R8, derived from ADR-0005 and the F02 brief (not from ReportTests):
/// boundaries, privacy, permissions, retention. The Postgres cases run only when LE_TEST_PG is set.
/// </summary>
public sealed class ReportQaTests
{
    private const string Base = "/api/v1";
    private sealed record IdDto(Guid Id);

    private static object Tr(string title = "Q") => new
    {
        title, shortAnswer = "a", level5To7 = "b", level8To10 = "c", level11To12 = "d", learningObjective = "o", method = "original",
        engine = (string?)null,
        quiz = new[] { new { kind = "true_false", prompt = "p", options = new[] { "Y", "N" }, correctIndex = 0 } },
    };

    private static async Task<(HttpClient author, HttpClient reviewer, Guid q)> SetupAsync(ContentApiFactory f)
    {
        var author = await f.StaffAsync("qa-author", "Author");
        var reviewer = await f.StaffAsync("qa-reviewer", "Reviewer");
        var c = await reviewer.PostAsJsonAsync($"{Base}/cms/categories", new { slug = "qa", sortOrder = 1 });
        var cat = (await c.Content.ReadFromJsonAsync<IdDto>())!.Id;
        var r = await author.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId = cat, tags = new[] { "t" }, ageBands = new[] { "5-7" }, isFree = true });
        var id = (await r.Content.ReadFromJsonAsync<IdDto>())!.Id;
        (await author.PostAsJsonAsync($"{Base}/cms/questions/{id}/sources", new { citation = "NASA", url = "https://spaceplace.nasa.gov/x/", dateChecked = "2026-12-01" })).EnsureSuccessStatusCode();
        (await author.PutAsJsonAsync($"{Base}/cms/questions/{id}/translations/mk", Tr())).EnsureSuccessStatusCode();
        return (author, reviewer, id);
    }

    private static Task<HttpResponseMessage> Raw(HttpClient c, Guid q, string json, HttpClient? asAuth = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, $"{Base}/content/questions/{q}/reports") { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        if (asAuth?.DefaultRequestHeaders.Authorization is { } a) req.Headers.Authorization = a;
        return c.SendAsync(req);
    }

    private static async Task<List<ContentReport>> Rows(ContentApiFactory f)
    {
        using var db = f.NewContentDb();
        return await db.ContentReports.AsNoTracking().ToListAsync();
    }

    [Theory]
    [InlineData("wrong_fact")] [InlineData("unclear")] [InlineData("typo_translation")]
    [InlineData("quiz_wrong")] [InlineData("inappropriate")] [InlineData("other")]
    public async Task Every_reason_code_is_accepted_anonymously(string reason)
    {
        using var f = new ContentApiFactory();
        var (_, _, q) = await SetupAsync(f);
        var res = await Raw(f.CreateClient(), q, $$"""{"reasonCode":"{{reason}}","locale":"mk"}""");
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        Assert.Equal("", await res.Content.ReadAsStringAsync());
        Assert.Equal(reason, (await Rows(f)).Single().ReasonCode);
    }

    [Theory]
    [InlineData("""{"reasonCode":"WRONG_FACT","locale":"mk"}""")]
    [InlineData("""{"reasonCode":"bogus","locale":"mk"}""")]
    [InlineData("""{"locale":"mk"}""")]
    [InlineData("""{"reasonCode":"other"}""")]
    [InlineData("""{"reasonCode":"other","locale":"mk","userId":"abc"}""")]
    [InlineData("""{"reasonCode":"other","locale":"mk","profileId":"abc","deviceId":"d","email":"a@b.c"}""")]
    [InlineData("""{"reasonCode":"other","locale":"123456789"}""")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("")]
    public async Task Malformed_or_identifying_bodies_are_400_and_store_nothing(string body)
    {
        using var f = new ContentApiFactory();
        var (_, _, q) = await SetupAsync(f);
        var res = await Raw(f.CreateClient(), q, body);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Empty(await Rows(f));
    }

    [Fact]
    public async Task Body_limit_is_exactly_1024_bytes()
    {
        using var f = new ContentApiFactory();
        var (_, _, q) = await SetupAsync(f);
        var core = """{"reasonCode":"other","locale":"mk"}""";
        Assert.Equal(HttpStatusCode.Accepted, (await Raw(f.CreateClient(), q, core + new string(' ', 1024 - core.Length))).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await Raw(f.CreateClient(), q, core + new string(' ', 1025 - core.Length))).StatusCode);
    }

    [Fact]
    public async Task Anonymous_note_is_rejected_but_a_signed_in_parent_note_of_280_is_kept_and_281_rejected()
    {
        using var f = new ContentApiFactory();
        var (_, _, q) = await SetupAsync(f);
        var anon = f.CreateClient();
        var parent = await f.ParentAsync("qa-parent");
        Assert.Equal(HttpStatusCode.BadRequest, (await Raw(anon, q, """{"reasonCode":"other","locale":"mk","note":"hi"}""")).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Raw(parent, q, $$"""{"reasonCode":"other","locale":"mk","note":"{{new string('x', 280)}}"}""")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Raw(parent, q, $$"""{"reasonCode":"other","locale":"mk","note":"{{new string('x', 281)}}"}""")).StatusCode);
        // zero-width padding does not count towards the limit
        Assert.Equal(HttpStatusCode.Accepted, (await Raw(parent, q, $$"""{"reasonCode":"unclear","locale":"mk","note":"{{new string('y', 280)}}​​"}""")).StatusCode);
        var rows = await Rows(f);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(280, r.Note!.Length));
    }

    [Fact]
    public async Task A_garbage_bearer_token_is_treated_as_anonymous_and_cannot_attach_a_note()
    {
        using var f = new ContentApiFactory();
        var (_, _, q) = await SetupAsync(f);
        var c = f.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "garbage.token.value");
        var noNote = await Raw(c, q, """{"reasonCode":"other","locale":"mk"}""");
        var withNote = await Raw(c, q, """{"reasonCode":"other","locale":"mk","note":"hi"}""");
        Assert.Equal(HttpStatusCode.Accepted, noNote.StatusCode);
        Assert.True(withNote.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized, withNote.StatusCode.ToString());
        Assert.DoesNotContain(await Rows(f), r => r.Note != null);
    }

    [Fact]
    public async Task Html_in_a_note_is_stored_and_returned_verbatim_as_json_text_never_as_markup()
    {
        using var f = new ContentApiFactory();
        var (_, reviewer, q) = await SetupAsync(f);
        var parent = await f.ParentAsync("qa-parent2");
        const string html = "<img src=x onerror=alert(1)>";
        Assert.Equal(HttpStatusCode.Accepted, (await Raw(parent, q, $$"""{"reasonCode":"other","locale":"mk","note":"{{html}}"}""")).StatusCode);
        var list = await reviewer.GetAsync($"{Base}/cms/reports");
        Assert.StartsWith("application/json", list.Content.Headers.ContentType!.MediaType);
        Assert.Contains("onerror", await list.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Reports_never_write_reader_data_to_logs_and_the_response_never_echoes_the_note()
    {
        var sink = new List<string>();
        using var f = new ContentApiFactory { LogProvider = new Sink(sink) };
        var (_, _, q) = await SetupAsync(f);
        var c = await f.ParentAsync("qa-parent3");
        var res = await Raw(c, q, """{"reasonCode":"other","locale":"mk","note":"CANARY-NOTE-7731"}""");
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        Assert.DoesNotContain("CANARY", await res.Content.ReadAsStringAsync());
        Assert.NotEmpty(sink);
        Assert.DoesNotContain(sink, s => s.Contains("CANARY-NOTE-7731"));
    }

    private sealed class Sink(List<string> lines) : ILoggerProvider
    {
        public ILogger CreateLogger(string c) => new L(lines);
        public void Dispose() { }
        private sealed class L(List<string> lines) : ILogger
        {
            public IDisposable? BeginScope<T>(T state) where T : notnull => null;
            public bool IsEnabled(LogLevel l) => true;
            public void Log<T>(LogLevel l, EventId e, T s, Exception? x, Func<T, Exception?, string> fmt) { lock (lines) lines.Add(fmt(s, x) + (x?.ToString() ?? "")); }
        }
    }

    [Fact]
    public async Task Inbox_requires_staff_parents_and_anonymous_are_refused_and_publisher_cannot_act()
    {
        using var f = new ContentApiFactory();
        var (_, _, q) = await SetupAsync(f);
        await Raw(f.CreateClient(), q, """{"reasonCode":"other","locale":"mk"}""");
        var id = (await Rows(f)).Single().Id;
        var parent = await f.ParentAsync("qa-parent4");
        var publisher = await f.StaffAsync("qa-pub", "Publisher");
        foreach (var c in new[] { f.CreateClient(), parent })
        {
            var code = (await c.GetAsync($"{Base}/cms/reports")).StatusCode;
            Assert.True(code is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, code.ToString());
            code = (await c.GetAsync($"{Base}/cms/reports/{id}")).StatusCode;
            Assert.True(code is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, code.ToString());
            code = (await c.PostAsJsonAsync($"{Base}/cms/reports/{id}/reject", new { note = "x" })).StatusCode;
            Assert.True(code is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, code.ToString());
        }
        Assert.Equal(HttpStatusCode.OK, (await publisher.GetAsync($"{Base}/cms/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await publisher.PostAsJsonAsync($"{Base}/cms/reports/{id}/triage", new { note = "x" })).StatusCode);
        Assert.Equal("open", (await Rows(f)).Single().Status);
    }

    [Fact]
    public async Task Resolve_is_gated_on_a_revision_newer_than_the_one_reported_even_for_a_late_report()
    {
        using var f = new ContentApiFactory();
        var (author, reviewer, q) = await SetupAsync(f);
        (await author.PutAsJsonAsync($"{Base}/cms/questions/{q}/translations/mk", Tr("v2"))).EnsureSuccessStatusCode(); // rev 2
        await Raw(f.CreateClient(), q, """{"reasonCode":"wrong_fact","locale":"mk"}"""); // reported at rev 2
        var id = (await Rows(f)).Single().Id;
        // An edit made BEFORE the report does not count.
        Assert.Equal(HttpStatusCode.Conflict, (await reviewer.PostAsJsonAsync($"{Base}/cms/reports/{id}/resolve", new { note = "fixed" })).StatusCode);
        // Whitespace-only note: 400 (note check precedes revision check) - not a 409 and not a resolve.
        Assert.Equal(HttpStatusCode.BadRequest, (await reviewer.PostAsJsonAsync($"{Base}/cms/reports/{id}/resolve", new { note = "   " })).StatusCode);
        (await author.PutAsJsonAsync($"{Base}/cms/questions/{q}/translations/mk", Tr("v3"))).EnsureSuccessStatusCode(); // rev 3
        Assert.Equal(HttpStatusCode.NoContent, (await reviewer.PostAsJsonAsync($"{Base}/cms/reports/{id}/resolve", new { note = "fixed" })).StatusCode);
        var row = (await Rows(f)).Single();
        Assert.Equal(("resolved", 3, 2), (row.Status, row.ResolutionRevision, row.RevisionAtReport));
        Assert.NotNull(row.ResolvedAt);
        var detail = await reviewer.GetFromJsonAsync<System.Text.Json.JsonElement>($"{Base}/cms/reports/{id}");
        Assert.Equal("resolved", detail.GetProperty("events").EnumerateArray().Last().GetProperty("action").GetString());
    }

    [Fact]
    public async Task Resolving_a_report_does_not_change_any_translation_text_or_revision()
    {
        using var f = new ContentApiFactory();
        var (author, reviewer, q) = await SetupAsync(f);
        await Raw(f.CreateClient(), q, """{"reasonCode":"typo_translation","locale":"mk"}""");
        (await author.PutAsJsonAsync($"{Base}/cms/questions/{q}/translations/mk", Tr("edited"))).EnsureSuccessStatusCode();
        using (var db = f.NewContentDb()) { var before = await db.QuestionTranslations.AsNoTracking().SingleAsync(); Assert.Equal(2, before.Revision); }
        var id = (await Rows(f)).Single().Id;
        (await reviewer.PostAsJsonAsync($"{Base}/cms/reports/{id}/resolve", new { note = "ok" })).EnsureSuccessStatusCode();
        using var after = f.NewContentDb();
        var t = await after.QuestionTranslations.AsNoTracking().SingleAsync();
        Assert.Equal((2, "edited"), (t.Revision, t.Title));
    }

    [Fact]
    public async Task List_rejects_unknown_filters_and_filters_by_locale_and_reason()
    {
        using var f = new ContentApiFactory();
        var (_, reviewer, q) = await SetupAsync(f);
        await Raw(f.CreateClient(), q, """{"reasonCode":"other","locale":"mk"}""");
        await Raw(f.CreateClient(), q, """{"reasonCode":"unclear","locale":"mk"}""");
        Assert.Equal(HttpStatusCode.BadRequest, (await reviewer.GetAsync($"{Base}/cms/reports?status=nope")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await reviewer.GetAsync($"{Base}/cms/reports?reason=nope")).StatusCode);
        var one = await reviewer.GetFromJsonAsync<List<System.Text.Json.JsonElement>>($"{Base}/cms/reports?reason=unclear");
        Assert.Single(one!);
        Assert.Empty((await reviewer.GetFromJsonAsync<List<System.Text.Json.JsonElement>>($"{Base}/cms/reports?locale=en"))!);
        Assert.Empty((await reviewer.GetFromJsonAsync<List<System.Text.Json.JsonElement>>($"{Base}/cms/reports?status=resolved"))!);
    }

    // ---- retention (founder decision 2) ----

    private static async Task<(ContentDb db, Guid q)> SeedDbAsync(ContentApiFactory f)
    {
        var (_, _, q) = await SetupAsync(f);
        return (f.NewContentDb(), q);
    }

    private static ContentReport Row(Guid q, Guid t, string status, DateTimeOffset? resolvedAt, string? note = "n") => new()
    {
        Id = Guid.NewGuid(), QuestionId = q, Locale = "mk", TranslationId = t, RevisionAtReport = 1, ReasonCode = "other", Note = note, ReportCount = 3,
        Status = status, CreatedAt = DateTimeOffset.UnixEpoch, LastReportedAt = DateTimeOffset.UnixEpoch, ResolvedAt = resolvedAt, ResolutionNote = "staff", ResolvedBy = Guid.NewGuid(),
    };

    [Fact]
    public async Task Purge_boundary_triaged_and_null_resolved_at_are_safe_and_counts_and_staff_history_survive()
    {
        using var f = new ContentApiFactory();
        var (db, q) = await SeedDbAsync(f);
        var t = (await db.QuestionTranslations.AsNoTracking().SingleAsync()).Id;
        var now = new DateTimeOffset(2028, 3, 31, 12, 0, 0, TimeSpan.Zero); // month-end: AddMonths(-12) = 2027-03-31
        var cutoff = now.AddMonths(-12);
        var exactly = Row(q, t, "resolved", cutoff);
        var justInside = Row(q, t, "resolved", cutoff.AddSeconds(1));
        var justOutside = Row(q, t, "rejected", cutoff.AddSeconds(-1));
        var triaged = Row(q, t, "triaged", cutoff.AddYears(-5));
        var open = Row(q, t, "open", null);
        var closedNoDate = Row(q, t, "resolved", null);
        var noNote = Row(q, t, "resolved", cutoff.AddYears(-1), note: null);
        db.ContentReports.AddRange(exactly, justInside, justOutside, triaged, open, closedNoDate, noNote);
        db.ContentReportEvents.Add(new ContentReportEvent { Id = Guid.NewGuid(), ReportId = exactly.Id, Action = "resolved", ActorId = Guid.NewGuid(), ActorName = "e", Note = "staff", At = cutoff });
        await db.SaveChangesAsync();

        Assert.Equal(2, await new ReportNotePurger(db, Options.Create(new ReportOptions())).PurgeAsync(now));
        using var check = f.NewContentDb();
        var rows = await check.ContentReports.AsNoTracking().ToDictionaryAsync(r => r.Id);
        Assert.Null(rows[exactly.Id].Note);
        Assert.Null(rows[justOutside.Id].Note);
        Assert.Equal("n", rows[justInside.Id].Note);
        Assert.Equal("n", rows[triaged.Id].Note);
        Assert.Equal("n", rows[open.Id].Note);
        Assert.Equal("n", rows[closedNoDate.Id].Note);
        Assert.All(new[] { exactly, justOutside }.Select(r => rows[r.Id]), r => { Assert.Equal(3, r.ReportCount); Assert.Equal("staff", r.ResolutionNote); Assert.Equal("other", r.ReasonCode); });
        Assert.Equal(1, await check.ContentReportEvents.CountAsync());
        Assert.Equal("staff", (await check.ContentReportEvents.AsNoTracking().SingleAsync()).Note);
    }

    [Fact]
    public async Task Purge_honours_the_configured_retention_months()
    {
        using var f = new ContentApiFactory();
        var (db, q) = await SeedDbAsync(f);
        var t = (await db.QuestionTranslations.AsNoTracking().SingleAsync()).Id;
        var now = new DateTimeOffset(2028, 6, 1, 0, 0, 0, TimeSpan.Zero);
        db.ContentReports.Add(Row(q, t, "resolved", now.AddMonths(-7)));
        await db.SaveChangesAsync();
        Assert.Equal(0, await new ReportNotePurger(db, Options.Create(new ReportOptions())).PurgeAsync(now));
        Assert.Equal(1, await new ReportNotePurger(db, Options.Create(new ReportOptions { NoteRetentionMonths = 6 })).PurgeAsync(now));
    }

    [Fact]
    public void Purger_and_its_hosted_service_registration_resolve_from_the_container()
    {
        using var f = new ContentApiFactory();
        using var scope = f.Services.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetService<ReportNotePurger>());
        // The hourly job must actually be registered in the host (a purger nobody runs would silently keep notes forever).
        Assert.Contains(f.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>(), s => s is ReportNotePurgeService);
    }

    private sealed class CaptureLogger : ILogger<ReportNotePurgeService>
    {
        public readonly List<(LogLevel Level, string Text, Exception? Ex)> Entries = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception), exception));
    }

    [Fact]
    public async Task A_failing_purge_run_is_logged_as_a_warning_and_does_not_stop_the_service()
    {
        // ContentDb on an empty SQLite database has no tables, so the purge throws on its first run.
        using var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        conn.Open();
        var services = new ServiceCollection();
        services.AddDbContext<ContentDb>(o => o.UseSqlite(conn));
        services.AddSingleton(Options.Create(new ReportOptions()));
        services.AddScoped<ReportNotePurger>();
        using var sp = services.BuildServiceProvider();
        var log = new CaptureLogger();
        using var svc = new ReportNotePurgeService(sp.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System, log);
        await svc.StartAsync(CancellationToken.None);
        for (var i = 0; i < 100 && log.Entries.Count == 0; i++) await Task.Delay(50);
        await svc.StopAsync(CancellationToken.None);
        var warn = Assert.Single(log.Entries, e => e.Level == LogLevel.Warning);
        Assert.NotNull(warn.Ex);
    }

    [Fact]
    public async Task Api_responses_carry_nosniff()
    {
        using var f = new ContentApiFactory();
        using var res = await f.CreateClient().GetAsync(Base + "/");
        Assert.True(res.Headers.TryGetValues("X-Content-Type-Options", out var v));
        Assert.Equal("nosniff", Assert.Single(v!));
    }
}
