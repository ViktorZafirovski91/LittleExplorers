using LittleExplorers.SharedKernel;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using LittleExplorers.Modules.Content.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Content.Tests;

/// <summary>F02-R8 (ADR-0005): reader error reports and the CMS triage inbox.</summary>
public sealed class ReportTests
{
    private const string Base = "/api/v1";

    private static object Translation(string title = "Зошто е небото сино?") => new
    {
        title, shortAnswer = "Затоа што сината светлина се расејува најмногу.",
        level5To7 = "Сончевата светлина има многу бои.", level8To10 = "Атмосферата ја расејува сината светлина повеќе.",
        level11To12 = "Рејлиевото расејување зависи од бранова должина.", learningObjective = "Расејување", method = "original",
        engine = (string?)null,
        quiz = new[] { new { kind = "true_false", prompt = "Небото е сино поради расејување.", options = new[] { "Точно", "Неточно" }, correctIndex = 0 } },
    };

    private sealed record IdDto(Guid Id);

    private sealed class Env(ContentApiFactory f, HttpClient author, HttpClient reviewer, Guid question)
    {
        public ContentApiFactory Factory { get; } = f;
        public HttpClient Author { get; } = author;
        public HttpClient Reviewer { get; } = reviewer;
        public Guid Question { get; } = question;
    }

    /// <summary>A question with a Macedonian translation (revision 1). English is deliberately missing.</summary>
    private static async Task<Env> SetupAsync(ContentApiFactory f)
    {
        var author = await f.StaffAsync("author", "Author");
        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        var c = await reviewer.PostAsJsonAsync($"{Base}/cms/categories", new { slug = "space", sortOrder = 1 });
        c.EnsureSuccessStatusCode();
        var cat = (await c.Content.ReadFromJsonAsync<IdDto>())!.Id;
        var q = await author.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId = cat, tags = new[] { "sky" }, ageBands = new[] { "5-7" }, isFree = true });
        q.EnsureSuccessStatusCode();
        var id = (await q.Content.ReadFromJsonAsync<IdDto>())!.Id;
        (await author.PostAsJsonAsync($"{Base}/cms/questions/{id}/sources", new { citation = "NASA", url = "https://spaceplace.nasa.gov/blue-sky/", dateChecked = "2026-12-01" })).EnsureSuccessStatusCode();
        (await author.PutAsJsonAsync($"{Base}/cms/questions/{id}/translations/mk", Translation())).EnsureSuccessStatusCode();
        return new Env(f, author, reviewer, id);
    }

    private static Task<HttpResponseMessage> Report(HttpClient c, Guid q, object body) => c.PostAsJsonAsync($"{Base}/content/questions/{q}/reports", body);
    private static Task<HttpResponseMessage> Report(HttpClient c, Guid q, string reason = "wrong_fact", string locale = "mk", string? note = null) =>
        Report(c, q, new { reasonCode = reason, locale, note });

    private static async Task<List<ContentReport>> RowsAsync(ContentApiFactory f)
    {
        using var db = f.NewContentDb();
        return await db.ContentReports.AsNoTracking().ToListAsync();
    }

    private static async Task<Guid> OnlyReportIdAsync(ContentApiFactory f) => (await RowsAsync(f)).Single().Id;

    private static Task<HttpResponseMessage> Act(HttpClient c, Guid id, string action, string? note) =>
        c.PostAsJsonAsync($"{Base}/cms/reports/{id}/{action}", new { note });

    [Fact]
    public async Task Anonymous_report_is_accepted_with_an_empty_202_and_stores_no_reporter_data()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        var r = await Report(f.CreateClient(), e.Question);
        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        Assert.Equal(string.Empty, await r.Content.ReadAsStringAsync());
        var row = Assert.Single(await RowsAsync(f));
        Assert.Equal("open", row.Status);
        Assert.Equal(1, row.ReportCount);
        Assert.Equal(1, row.RevisionAtReport);
        Assert.Null(row.Note);
    }

    [Fact]
    public void Report_tables_have_no_column_that_could_identify_the_reporter()
    {
        using var f = new ContentApiFactory();
        f.CreateClient(); // starts the host, which creates the tables
        using var db = f.NewContentDb();
        var banned = new[] { "user", "profile", "device", "ip", "email", "account", "reporter", "agent", "session" };
        foreach (var type in new[] { typeof(ContentReport), typeof(ContentReportEvent) })
        {
            var entity = db.Model.FindEntityType(type)!;
            var table = entity.GetTableName()!;
            var columns = TableColumns(db, table);
            Assert.NotEmpty(columns);
            foreach (var column in columns)
                Assert.DoesNotContain(banned, b => column.Contains(b, StringComparison.OrdinalIgnoreCase));
        }
        // staff columns exist only on the staff-facing side (resolved_by / triaged_by / actor), never from the public path
        var names = db.Model.FindEntityType(typeof(ContentReport))!.GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain("CreatedBy", names);
    }

    private static List<string> TableColumns(ContentDb db, string table)
    {
        using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = "SELECT name FROM pragma_table_info($table)";
        var p = cmd.CreateParameter();
        p.ParameterName = "$table";
        p.Value = table;
        cmd.Parameters.Add(p);
        var names = new List<string>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) names.Add(reader.GetString(0));
        return names;
    }

    [Fact]
    public async Task Noteless_duplicates_collapse_and_other_reasons_do_not()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        var anon = f.CreateClient();
        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.Accepted, (await Report(anon, e.Question)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Report(anon, e.Question, "typo_translation")).StatusCode);
        var rows = await RowsAsync(f);
        Assert.Equal(2, rows.Count);
        var wrongFact = rows.Single(r => r.ReasonCode == "wrong_fact");
        Assert.Equal(3, wrongFact.ReportCount);
        Assert.True(wrongFact.LastReportedAt >= wrongFact.CreatedAt);
    }

    [Fact]
    public async Task A_closed_report_is_not_reopened_by_a_repeat_report()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        await Report(f.CreateClient(), e.Question);
        var id = await OnlyReportIdAsync(f);
        Assert.Equal(HttpStatusCode.NoContent, (await Act(e.Author, id, "reject", "Not an error.")).StatusCode);
        await Report(f.CreateClient(), e.Question);
        var rows = await RowsAsync(f);
        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows.Single(r => r.Id == id).ReportCount);
        Assert.Single(rows, r => r.Status == "open");
    }

    [Fact]
    public async Task Concurrent_duplicate_insert_is_blocked_by_the_database()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        await Report(f.CreateClient(), e.Question);
        using var db = f.NewContentDb();
        var existing = (await RowsAsync(f)).Single();
        db.ContentReports.Add(new ContentReport
        {
            Id = Guid.NewGuid(), QuestionId = existing.QuestionId, Locale = "mk", TranslationId = existing.TranslationId, RevisionAtReport = 1,
            ReasonCode = "wrong_fact", Status = "open", CreatedAt = DateTimeOffset.UtcNow, LastReportedAt = DateTimeOffset.UtcNow,
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Unknown_archived_and_untranslated_targets_give_the_same_404()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        var anon = f.CreateClient();
        var unknown = await Report(anon, Guid.NewGuid());
        var noLocale = await Report(anon, e.Question, locale: "en");
        var badLocale = await Report(anon, e.Question, locale: "xx");
        (await e.Reviewer.PostAsync($"{Base}/cms/questions/{e.Question}/archive", null)).EnsureSuccessStatusCode();
        var archived = await Report(anon, e.Question);
        var bodies = new List<string>();
        foreach (var r in new[] { unknown, noLocale, badLocale, archived })
        {
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
            bodies.Add(await r.Content.ReadAsStringAsync());
        }
        Assert.Single(bodies.Distinct());
        Assert.Empty(await RowsAsync(f));
    }

    [Fact]
    public async Task Invalid_input_is_a_400()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        var anon = f.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await Report(anon, e.Question, "nonsense")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Report(anon, e.Question, new { locale = "mk" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Report(anon, e.Question, new { reasonCode = "other", locale = "mk", userId = "x" })).StatusCode);
        var junk = await anon.PostAsync($"{Base}/content/questions/{e.Question}/reports", new StringContent("{not json", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, junk.StatusCode);
        Assert.Empty(await RowsAsync(f));
    }

    [Fact]
    public async Task A_body_over_1_kb_is_rejected()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        var big = new StringContent("{\"reasonCode\":\"other\",\"locale\":\"mk\",\"note\":\"" + new string('a', 1100) + "\"}", Encoding.UTF8, "application/json");
        var r = await f.CreateClient().PostAsync($"{Base}/content/questions/{e.Question}/reports", big);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, r.StatusCode);
        Assert.Empty(await RowsAsync(f));
    }

    [Fact]
    public async Task A_note_needs_a_signed_in_parent_and_is_cleaned_and_capped()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        var anon = f.CreateClient();
        var denied = await Report(anon, e.Question, note: "The answer is wrong.");
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        Assert.Contains("signed in", await denied.Content.ReadAsStringAsync());
        // an invalid token is just anonymous
        var bad = f.CreateClient();
        bad.DefaultRequestHeaders.Authorization = new("Bearer", "garbage");
        Assert.Equal(HttpStatusCode.BadRequest, (await Report(bad, e.Question, note: "x")).StatusCode);
        // whitespace-only counts as no note
        Assert.Equal(HttpStatusCode.Accepted, (await Report(anon, e.Question, note: "  \t ")).StatusCode);

        var parent = await f.ParentAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Report(parent, e.Question, note: new string('a', 281))).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Report(parent, e.Question, note: "  Wrong\u0000 \u0007fact\r\n here  ")).StatusCode);
        var noted = (await RowsAsync(f)).Single(r => r.Note != null);
        Assert.DoesNotContain(noted.Note!, c => char.IsControl(c));
        Assert.Equal("Wrong fact here", noted.Note);
    }

    [Fact]
    public async Task Noted_reports_are_capped_at_five_open_per_translation_and_extras_are_silently_dropped()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        var parent = await f.ParentAsync();
        for (var i = 0; i < 7; i++)
            Assert.Equal(HttpStatusCode.Accepted, (await Report(parent, e.Question, "other", note: $"note {i}")).StatusCode);
        Assert.Equal(5, (await RowsAsync(f)).Count(r => r.Note != null));
    }

    [Fact]
    public async Task RequireSignedIn_turns_anonymous_reports_into_401()
    {
        using var f = new ContentApiFactory(new() { ["Content:Reports:RequireSignedIn"] = "true" });
        var e = await SetupAsync(f);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Report(f.CreateClient(), e.Question)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Report(await f.ParentAsync(), e.Question)).StatusCode);
    }

    [Fact]
    public async Task The_rate_limit_is_configurable_and_returns_429()
    {
        using var f = new ContentApiFactory(new() { ["Content:Reports:PerMinute"] = "2" });
        var e = await SetupAsync(f);
        var anon = f.CreateClient();
        Assert.Equal(HttpStatusCode.Accepted, (await Report(anon, e.Question)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Report(anon, e.Question)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Report(anon, e.Question)).StatusCode);
    }

    [Fact]
    public async Task The_daily_limit_applies_too()
    {
        using var f = new ContentApiFactory(new() { ["Content:Reports:PerDay"] = "1" });
        var e = await SetupAsync(f);
        var anon = f.CreateClient();
        Assert.Equal(HttpStatusCode.Accepted, (await Report(anon, e.Question)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Report(anon, e.Question)).StatusCode);
    }

    [Fact]
    public async Task The_client_supplied_revision_is_ignored_and_the_current_revision_is_stored()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        (await e.Author.PutAsJsonAsync($"{Base}/cms/questions/{e.Question}/translations/mk", Translation("Нов наслов"))).EnsureSuccessStatusCode(); // revision 2
        var anon = f.CreateClient();
        await Report(anon, e.Question, new { reasonCode = "unclear", locale = "mk", revision = 1 });
        await Report(anon, e.Question, new { reasonCode = "typo_translation", locale = "mk", revision = 99 });
        await Report(anon, e.Question, new { reasonCode = "other", locale = "mk", revision = -5 });
        var rows = await RowsAsync(f);
        Assert.All(rows, r => Assert.Equal(2, r.RevisionAtReport));
        Assert.Equal(3, rows.Count);
    }

    [Fact]
    public void CleanNote_strips_bidi_zero_width_and_line_separator_characters()
    {
        var dirty = "a\u202Eb\u202Ac\u2066d\u2069e\u200Ef\u200Fg\u200Bh\u200Ci\u200Dj\u2060k\uFEFFl\u2028m\u2029n";
        Assert.Equal("abcdefghijklmn", ReportService.CleanNote(dirty));
        Assert.Null(ReportService.CleanNote("\u200B\u202E\uFEFF"));
    }

    [Fact]
    public async Task Long_staff_names_are_truncated_to_256_when_stored()
    {
        using var file = new FileDb();
        using (var seed = file.New())
            await new ReportService(seed, TimeProvider.System).SubmitAsync(file.QuestionId, "wrong_fact", "mk", null, null, false);
        using var db = file.New();
        var id = (await db.ContentReports.SingleAsync()).Id;
        var result = await new ReportService(db, TimeProvider.System).RejectAsync(id, "No change needed.", new Actor(Guid.NewGuid(), new string('N', 400), false));
        Assert.True(result.Ok);
        using var check = file.New();
        Assert.Equal(ReportService.MaxActorNameLength, (await check.ContentReports.SingleAsync()).ResolvedByName!.Length);
        Assert.Equal(ReportService.MaxActorNameLength, (await check.ContentReportEvents.SingleAsync()).ActorName.Length);
    }

    [Fact]
    public async Task The_default_list_shows_open_and_triaged_reports_and_closed_ones_only_by_status()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        var anon = f.CreateClient();
        await Report(anon, e.Question, "wrong_fact");
        await Report(anon, e.Question, "unclear");
        await Report(anon, e.Question, "other");
        var rows = await RowsAsync(f);
        Assert.Equal(HttpStatusCode.NoContent, (await Act(e.Author, rows.Single(r => r.ReasonCode == "unclear").Id, "triage", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Act(e.Author, rows.Single(r => r.ReasonCode == "other").Id, "reject", "Fine.")).StatusCode);
        Assert.Equal(2, (await e.Author.GetFromJsonAsync<JsonElement>($"{Base}/cms/reports")).GetArrayLength());
        Assert.Equal(1, (await e.Author.GetFromJsonAsync<JsonElement>($"{Base}/cms/reports?status=rejected")).GetArrayLength());
    }

    [Fact]
    public void Rate_limit_partitions_are_capped_and_overflow_shares_one_partition()
    {
        var keys = new RateLimitPartitionKeys(2);
        Assert.Equal("1.1.1.1", keys.Resolve("1.1.1.1"));
        Assert.Equal("2.2.2.2", keys.Resolve("2.2.2.2"));
        Assert.Equal(RateLimitPartitionKeys.Overflow, keys.Resolve("3.3.3.3"));
        Assert.Equal(RateLimitPartitionKeys.Overflow, keys.Resolve("4.4.4.4"));
        Assert.Equal("1.1.1.1", keys.Resolve("1.1.1.1"));
    }

    // ---- staff inbox

    [Fact]
    public async Task Staff_can_list_filter_and_read_reports_including_on_archived_questions()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        var anon = f.CreateClient();
        await Report(anon, e.Question, "wrong_fact");
        await Report(anon, e.Question, "unclear");
        (await e.Reviewer.PostAsync($"{Base}/cms/questions/{e.Question}/archive", null)).EnsureSuccessStatusCode();
        var publisher = await f.StaffAsync("publisher", "Publisher");

        async Task<JsonElement> Get(string url) => (await publisher.GetFromJsonAsync<JsonElement>(url));
        Assert.Equal(2, (await Get($"{Base}/cms/reports")).GetArrayLength());
        Assert.Equal(1, (await Get($"{Base}/cms/reports?reason=unclear")).GetArrayLength());
        Assert.Equal(0, (await Get($"{Base}/cms/reports?locale=en")).GetArrayLength());
        Assert.Equal(2, (await Get($"{Base}/cms/reports?status=open&locale=mk")).GetArrayLength());
        Assert.Equal(0, (await Get($"{Base}/cms/reports?status=resolved")).GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, (await publisher.GetAsync($"{Base}/cms/reports?status=bogus")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await publisher.GetAsync($"{Base}/cms/reports?reason=bogus")).StatusCode);

        var id = (await RowsAsync(f)).First().Id;
        var detail = await Get($"{Base}/cms/reports/{id}");
        Assert.Equal("open", detail.GetProperty("status").GetString());
        var tr = detail.GetProperty("translation");
        Assert.Equal(1, tr.GetProperty("currentRevision").GetInt32());
        Assert.Equal("machine_draft", tr.GetProperty("status").GetString());
        Assert.True(tr.GetProperty("questionArchived").GetBoolean());
        Assert.Equal(0, detail.GetProperty("events").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await publisher.GetAsync($"{Base}/cms/reports/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Only_staff_can_use_the_inbox_and_the_publisher_is_read_only()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        await Report(f.CreateClient(), e.Question);
        var id = await OnlyReportIdAsync(f);
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().GetAsync($"{Base}/cms/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await f.ParentAsync()).GetAsync($"{Base}/cms/reports")).StatusCode);
        var publisher = await f.StaffAsync("publisher", "Publisher");
        Assert.Equal(HttpStatusCode.OK, (await publisher.GetAsync($"{Base}/cms/reports/{id}")).StatusCode);
        foreach (var action in new[] { "triage", "resolve", "reject" })
            Assert.Equal(HttpStatusCode.Forbidden, (await Act(publisher, id, action, "note")).StatusCode);
        Assert.Equal("open", (await RowsAsync(f)).Single().Status);
    }

    [Fact]
    public async Task Inappropriate_reports_need_a_reviewer_or_admin()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        await Report(f.CreateClient(), e.Question, "inappropriate");
        var id = await OnlyReportIdAsync(f);
        foreach (var action in new[] { "triage", "resolve", "reject" })
            Assert.Equal(HttpStatusCode.Forbidden, (await Act(e.Author, id, action, "note")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Act(e.Reviewer, id, "triage", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Act(e.Reviewer, id, "reject", "Fine for children.")).StatusCode);
    }

    [Fact]
    public async Task Triage_is_optional_once_only_and_recorded_as_an_event()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        await Report(f.CreateClient(), e.Question);
        var id = await OnlyReportIdAsync(f);
        Assert.Equal(HttpStatusCode.NoContent, (await e.Author.PostAsync($"{Base}/cms/reports/{id}/triage", null)).StatusCode); // no body at all
        Assert.Equal(HttpStatusCode.Conflict, (await Act(e.Author, id, "triage", "again")).StatusCode);
        var row = (await RowsAsync(f)).Single();
        Assert.Equal("triaged", row.Status);
        Assert.NotNull(row.TriagedBy);
        Assert.Equal(HttpStatusCode.NoContent, (await Act(e.Author, id, "reject", "Duplicate of known issue.")).StatusCode);
    }

    [Fact]
    public async Task Resolve_requires_a_note_and_a_newer_revision_then_links_it()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        await Report(f.CreateClient(), e.Question, "wrong_fact");
        var id = await OnlyReportIdAsync(f);

        Assert.Equal(HttpStatusCode.BadRequest, (await Act(e.Author, id, "resolve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Act(e.Author, id, "resolve", "  ")).StatusCode);
        var tooEarly = await Act(e.Author, id, "resolve", "Fixed the text.");
        Assert.Equal(HttpStatusCode.Conflict, tooEarly.StatusCode);
        Assert.Equal("open", (await RowsAsync(f)).Single().Status);

        (await e.Author.PutAsJsonAsync($"{Base}/cms/questions/{e.Question}/translations/mk", Translation("Исправен наслов"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await Act(e.Author, id, "resolve", "Corrected the title.")).StatusCode);

        var row = (await RowsAsync(f)).Single();
        Assert.Equal("resolved", row.Status);
        Assert.Equal(2, row.ResolutionRevision);
        Assert.Equal("Corrected the title.", row.ResolutionNote);
        Assert.NotNull(row.ResolvedBy);
        Assert.False(string.IsNullOrEmpty(row.ResolvedByName));

        var detail = await e.Author.GetFromJsonAsync<JsonElement>($"{Base}/cms/reports/{id}");
        var ev = detail.GetProperty("events");
        Assert.Equal(1, ev.GetArrayLength());
        Assert.Equal("resolved", ev[0].GetProperty("action").GetString());
        Assert.Equal("Corrected the title.", ev[0].GetProperty("note").GetString());
        Assert.Equal(2, detail.GetProperty("resolutionRevision").GetInt32());
    }

    [Fact]
    public async Task Reject_requires_a_note_and_needs_no_new_revision()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        await Report(f.CreateClient(), e.Question);
        var id = await OnlyReportIdAsync(f);
        Assert.Equal(HttpStatusCode.BadRequest, (await Act(e.Author, id, "reject", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Act(e.Author, id, "reject", "The text is correct.")).StatusCode);
        var row = (await RowsAsync(f)).Single();
        Assert.Equal("rejected", row.Status);
        Assert.Null(row.ResolutionRevision);
        Assert.Equal(HttpStatusCode.NotFound, (await Act(e.Author, Guid.NewGuid(), "reject", "x")).StatusCode);
    }

    [Fact]
    public async Task Closed_reports_are_immutable()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        await Report(f.CreateClient(), e.Question);
        var id = await OnlyReportIdAsync(f);
        Assert.Equal(HttpStatusCode.NoContent, (await Act(e.Author, id, "reject", "No change needed.")).StatusCode);
        foreach (var action in new[] { "triage", "resolve", "reject" })
            Assert.Equal(HttpStatusCode.Conflict, (await Act(e.Author, id, action, "again")).StatusCode);
        var row = (await RowsAsync(f)).Single();
        Assert.Equal("No change needed.", row.ResolutionNote);
        var detail = await e.Author.GetFromJsonAsync<JsonElement>($"{Base}/cms/reports/{id}");
        Assert.Equal(1, detail.GetProperty("events").GetArrayLength());
    }

    [Fact]
    public async Task Two_editors_cannot_both_close_the_same_report()
    {
        using var f = new ContentApiFactory();
        var e = await SetupAsync(f);
        await Report(f.CreateClient(), e.Question);
        var id = await OnlyReportIdAsync(f);

        using var first = f.NewContentDb();
        using var second = f.NewContentDb();
        var a = await first.ContentReports.SingleAsync(r => r.Id == id);
        var b = await second.ContentReports.SingleAsync(r => r.Id == id);
        a.Status = "rejected";
        await first.SaveChangesAsync();
        b.Status = "triaged";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    // ---- races, on a real file database with independent contexts (an in-memory connection is single-threaded)

    private sealed class FileDb : IDisposable
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"le-reports-{Guid.NewGuid():N}.db");
        public Guid QuestionId { get; } = Guid.NewGuid();
        public Guid TranslationId { get; } = Guid.NewGuid();

        public FileDb()
        {
            using var db = New();
            db.GetService<IRelationalDatabaseCreator>().CreateTables();
            var cat = new Category { Id = Guid.NewGuid(), Slug = "c" };
            db.Categories.Add(cat);
            db.Questions.Add(new Question { Id = QuestionId, CategoryId = cat.Id, CreatedAt = DateTimeOffset.UtcNow });
            db.QuestionTranslations.Add(new QuestionTranslation { Id = TranslationId, QuestionId = QuestionId, Locale = "mk", Revision = 1, UpdatedAt = DateTimeOffset.UtcNow });
            db.SaveChanges();
        }

        public ContentDb New() => new(new DbContextOptionsBuilder<ContentDb>().UseSqlite($"Data Source={_path}").Options);

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            File.Delete(_path);
        }
    }

    [Fact]
    public async Task Parallel_noteless_reports_never_fail_and_end_up_as_one_row()
    {
        using var file = new FileDb();
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
        {
            using var db = file.New();
            return await new ReportService(db, TimeProvider.System).SubmitAsync(file.QuestionId, "wrong_fact", "mk", null, null, false);
        }));
        Assert.All(results, r => Assert.True(r.Ok));
        using var check = file.New();
        var row = await check.ContentReports.SingleAsync();
        Assert.Equal(12, row.ReportCount);
    }

    [Fact]
    public async Task Parallel_closing_requests_let_exactly_one_win()
    {
        using var file = new FileDb();
        using (var seed = file.New())
            await new ReportService(seed, TimeProvider.System).SubmitAsync(file.QuestionId, "wrong_fact", "mk", null, null, false);
        Guid id;
        using (var q = file.New()) id = (await q.ContentReports.SingleAsync()).Id;

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i =>
        {
            using var db = file.New();
            return await new ReportService(db, TimeProvider.System).RejectAsync(id, $"note {i}", new Actor(Guid.NewGuid(), $"editor{i}", false));
        }));
        Assert.Single(results, r => r.Ok);
        Assert.All(results.Where(r => !r.Ok), r => Assert.Equal(Failure.Conflict, r.Failure));
        using var check = file.New();
        Assert.Equal(1, await check.ContentReportEvents.CountAsync());
    }

    [Fact]
    public async Task Purge_clears_notes_of_reports_closed_over_12_months_ago_and_keeps_everything_else()
    {
        using var file = new FileDb();
        var now = new DateTimeOffset(2027, 12, 10, 9, 0, 0, TimeSpan.Zero);
        using (var seed = file.New())
        {
            var svc = new ReportService(seed, TimeProvider.System);
            foreach (var n in new[] { "resolved old", "rejected old", "resolved recent", "open old" })
                Assert.True((await svc.SubmitAsync(file.QuestionId, "wrong_fact", "mk", null, n, true)).Ok);
            var rows = await seed.ContentReports.OrderBy(r => r.Note).ToListAsync();
            Close(rows.Single(r => r.Note == "resolved old"), ReportStatus.Resolved, now.AddMonths(-13));
            Close(rows.Single(r => r.Note == "rejected old"), ReportStatus.Rejected, now.AddMonths(-12));
            Close(rows.Single(r => r.Note == "resolved recent"), ReportStatus.Resolved, now.AddMonths(-11));
            rows.Single(r => r.Note == "open old").CreatedAt = now.AddMonths(-24);
            await seed.SaveChangesAsync();
        }

        int purged;
        using (var db = file.New())
            purged = await new ReportNotePurger(db, Microsoft.Extensions.Options.Options.Create(new ReportOptions())).PurgeAsync(now);
        Assert.Equal(2, purged);

        using var check = file.New();
        var after = await check.ContentReports.ToListAsync();
        Assert.Equal(4, after.Count);
        Assert.Equal(["open old", "resolved recent"], after.Where(r => r.Note != null).Select(r => r.Note!).OrderBy(n => n));
        Assert.All(after.Where(r => r.Status != ReportStatus.Open), r => Assert.Equal(1, r.ReportCount));
        Assert.Equal(2, after.Count(r => r.Note is null && r.Status is ReportStatus.Resolved or ReportStatus.Rejected));

        // idempotent
        using var again = file.New();
        Assert.Equal(0, await new ReportNotePurger(again, Microsoft.Extensions.Options.Options.Create(new ReportOptions())).PurgeAsync(now));
    }

    private static void Close(ContentReport r, string status, DateTimeOffset at)
    {
        r.Status = status;
        r.ResolvedAt = at;
        r.ResolvedBy = Guid.NewGuid();
    }
}
