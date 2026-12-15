using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LittleExplorers.Modules.Content.Data;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Content.Tests;

/// <summary>F02-R4 / ADR-0006 through the API: flags in the list, acknowledgement gate, glossary, roles.</summary>
public sealed class TranslationCheckApiTests
{
    private const string Base = "/api/v1";
    private const string MkSized = "Висок е 5 км.";
    private const string EnWrong = "It is 7 km high.";
    private const string EnRight = "It is 5 km high.";

    private static object Body(string level5To7, string method, string title = "Висина", object[]? quiz = null) => new
    {
        title, shortAnswer = "Кратко", level5To7, level8To10 = "Средно", level11To12 = "Напредно", learningObjective = "Цел",
        method, engine = (string?)null, quiz = quiz ?? Array.Empty<object>(),
    };

    private sealed record IdDto(Guid Id);

    private static async Task<Guid> NewQuestionAsync(HttpClient admin)
    {
        var cat = await admin.PostAsJsonAsync($"{Base}/cms/categories", new { slug = "space", sortOrder = 1 });
        cat.EnsureSuccessStatusCode();
        var categoryId = (await cat.Content.ReadFromJsonAsync<IdDto>())!.Id;
        var q = await admin.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId, tags = new[] { "sky" }, ageBands = new[] { "5-7" }, isFree = true });
        q.EnsureSuccessStatusCode();
        var id = (await q.Content.ReadFromJsonAsync<IdDto>())!.Id;
        (await admin.PostAsJsonAsync($"{Base}/cms/questions/{id}/sources", new { citation = "NASA", url = "https://spaceplace.nasa.gov/", dateChecked = "2026-12-01" })).EnsureSuccessStatusCode();
        return id;
    }

    private static Task<HttpResponseMessage> SaveMk(HttpClient c, Guid q, string text, string title = "Висина") =>
        c.PutAsJsonAsync($"{Base}/cms/questions/{q}/translations/mk", Body(text, "original", title));
    private static Task<HttpResponseMessage> SaveEn(HttpClient c, Guid q, string text) =>
        c.PutAsJsonAsync($"{Base}/cms/questions/{q}/translations/en", Body(text, "machine", "Height"));
    private static Task<HttpResponseMessage> Check(HttpClient c, Guid q, string locale = "en") => c.PostAsync($"{Base}/cms/questions/{q}/translations/{locale}/check", null);
    private static Task<HttpResponseMessage> Approve(HttpClient c, Guid q, string locale = "en") => c.PostAsync($"{Base}/cms/questions/{q}/translations/{locale}/approve", null);
    private static Task<HttpResponseMessage> Ack(HttpClient c, Guid q, string? note = "Reviewed the numbers by hand.", string locale = "en") =>
        c.PostAsJsonAsync($"{Base}/cms/questions/{q}/translations/{locale}/checks/acknowledge", new { note });
    private static Task<JsonElement> Checks(HttpClient c, Guid q, string locale = "en") =>
        c.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}/translations/{locale}/checks")!;

    private static async Task<(ContentApiFactory F, HttpClient Admin, Guid Q)> SetupAsync(string mk, string en)
    {
        var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var q = await NewQuestionAsync(admin);
        (await SaveMk(admin, q, mk)).EnsureSuccessStatusCode();
        (await SaveEn(admin, q, en)).EnsureSuccessStatusCode();
        return (f, admin, q);
    }

    private static async Task AssertUnacknowledged(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("checks_unacknowledged", (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact] // acceptance 3: a flagged translation is visibly marked in the queue data
    public async Task Mismatched_numbers_flag_the_translation_in_the_question_list()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnWrong);
        using var _ = f;
        var list = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/questions");
        var translations = list!.Single(x => x.GetProperty("id").GetGuid() == q).GetProperty("translations").EnumerateArray().ToDictionary(t => t.GetProperty("locale").GetString()!);
        var en = translations["en"].GetProperty("checks");
        Assert.Equal(2, en.GetProperty("errors").GetInt32()); // 5 km missing, 7 km extra
        Assert.Equal(0, en.GetProperty("warnings").GetInt32());
        Assert.False(en.GetProperty("acknowledged").GetBoolean());
        Assert.Equal(0, translations["mk"].GetProperty("checks").GetProperty("errors").GetInt32());
    }

    [Fact]
    public async Task The_checks_endpoint_returns_findings_with_both_excerpts()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnWrong);
        using var _ = f;
        var checks = await Checks(admin, q);
        Assert.Equal(1, checks.GetProperty("revision").GetInt32());
        Assert.Equal(1, checks.GetProperty("sourceRevision").GetInt32());
        Assert.Equal("error", checks.GetProperty("maxSeverity").GetString());
        Assert.Equal(JsonValueKind.Null, checks.GetProperty("acknowledgement").ValueKind);
        Assert.True(checks.GetProperty("requiresAcknowledgement").GetBoolean());
        var finding = checks.GetProperty("findings").EnumerateArray().First(x => x.GetProperty("code").GetString() == "number_missing");
        Assert.Equal("number_unit", finding.GetProperty("kind").GetString());
        Assert.Equal("error", finding.GetProperty("severity").GetString());
        Assert.Equal("level5To7", finding.GetProperty("field").GetString());
        Assert.Contains("5 км", finding.GetProperty("sourceExcerpt").GetString());
        Assert.False(string.IsNullOrWhiteSpace(finding.GetProperty("message").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(finding.GetProperty("targetExcerpt").GetString()));

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Base}/cms/questions/{q}/translations/fr/checks")).StatusCode);
    }

    [Fact] // a clean translation needs no acknowledgement
    public async Task A_clean_translation_goes_through_check_and_approve_without_acknowledgement()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnRight);
        using var _ = f;
        var checks = await Checks(admin, q);
        Assert.Equal(0, checks.GetProperty("findings").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, checks.GetProperty("maxSeverity").ValueKind);
        Assert.False(checks.GetProperty("requiresAcknowledgement").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Ack(admin, q)).StatusCode); // nothing to acknowledge
        Assert.Equal(HttpStatusCode.OK, (await Check(admin, q)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Approve(admin, q)).StatusCode);
    }

    [Fact]
    public async Task Check_and_approve_return_409_until_a_reviewer_acknowledges_with_a_note()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnWrong);
        using var _ = f;
        await AssertUnacknowledged(await Check(admin, q));

        Assert.Equal(HttpStatusCode.BadRequest, (await Ack(admin, q, "too short")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Ack(admin, q, null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Ack(admin, q, "The 7 km is correct, source differs.")).StatusCode); // self-acknowledgement is allowed

        var after = await Checks(admin, q);
        Assert.False(after.GetProperty("requiresAcknowledgement").GetBoolean());
        var ack = after.GetProperty("acknowledgement");
        Assert.Equal("The 7 km is correct, source differs.", ack.GetProperty("note").GetString());
        Assert.False(string.IsNullOrWhiteSpace(ack.GetProperty("by").GetString()));
        Assert.NotEqual(default(DateTimeOffset), ack.GetProperty("at").GetDateTimeOffset());
        Assert.Equal(2, after.GetProperty("findings").GetArrayLength()); // the findings stay visible

        Assert.Equal(HttpStatusCode.OK, (await Check(admin, q)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Approve(admin, q)).StatusCode);
    }

    [Fact] // approve is gated too, not only check
    public async Task Approve_is_gated_by_findings_that_appear_after_the_check()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnRight);
        using var _ = f;
        Assert.Equal(HttpStatusCode.OK, (await Check(admin, q)).StatusCode);
        (await SaveMk(admin, q, MkSized, title: "Висина 2")).EnsureSuccessStatusCode(); // source edit: en stays founder_checked but is now flagged
        var detail = await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}");
        var en = detail.GetProperty("translations").EnumerateArray().Single(t => t.GetProperty("locale").GetString() == "en");
        Assert.Equal("founder_checked", en.GetProperty("status").GetString());
        await AssertUnacknowledged(await Approve(admin, q));
        Assert.Equal(HttpStatusCode.OK, (await Ack(admin, q)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Approve(admin, q)).StatusCode);
    }

    [Fact] // L4: the database itself refuses a duplicate (translation, revision, fingerprint)
    public async Task The_database_rejects_a_duplicate_acknowledgement_row()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnWrong);
        using var _ = f;
        Assert.Equal(HttpStatusCode.OK, (await Ack(admin, q)).StatusCode);
        using var db = f.NewContentDb();
        var first = await db.TranslationCheckAcks.AsNoTracking().SingleAsync();
        db.TranslationCheckAcks.Add(new LittleExplorers.Modules.Content.Domain.TranslationCheckAck
        {
            Id = Guid.NewGuid(), TranslationId = first.TranslationId, Revision = first.Revision, FindingsFingerprint = first.FindingsFingerprint,
            ActorId = first.ActorId, ActorName = first.ActorName, Note = "A duplicate row.", At = DateTimeOffset.UtcNow,
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact] // L4: parallel identical acknowledgements all succeed and leave exactly one row
    public async Task Parallel_identical_acknowledgements_succeed_and_write_one_row()
    {
        using var f = new ContentApiFactory([], fileBacked: true); // real concurrent connections, as in production
        var admin = await f.AdminAsync();
        var q = await NewQuestionAsync(admin);
        (await SaveMk(admin, q, MkSized)).EnsureSuccessStatusCode();
        (await SaveEn(admin, q, EnWrong)).EnsureSuccessStatusCode();
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Ack(admin, q)));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        using var db = f.NewContentDb();
        Assert.Equal(1, await db.TranslationCheckAcks.CountAsync());
    }

    [Fact]
    public async Task An_acknowledgement_is_invalidated_by_an_edit_and_a_repeat_is_not_recorded_twice()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnWrong);
        using var _ = f;
        Assert.Equal(HttpStatusCode.OK, (await Ack(admin, q)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Ack(admin, q, "Same findings, second click.")).StatusCode);
        using (var db = f.NewContentDb()) Assert.Equal(1, await db.TranslationCheckAcks.CountAsync()); // idempotent, append-only

        (await SaveEn(admin, q, "It is 8 km high.")).EnsureSuccessStatusCode(); // any edit: new revision, new findings
        Assert.True((await Checks(admin, q)).GetProperty("requiresAcknowledgement").GetBoolean());
        await AssertUnacknowledged(await Check(admin, q));
        Assert.Equal(HttpStatusCode.OK, (await Ack(admin, q)).StatusCode);
        using (var db = f.NewContentDb()) Assert.Equal(2, await db.TranslationCheckAcks.CountAsync()); // the first row is still there

        // even an edit that leaves the findings unchanged is a new revision and needs its own acknowledgement
        (await SaveEn(admin, q, "It is 8 km high.")).EnsureSuccessStatusCode();
        Assert.True((await Checks(admin, q)).GetProperty("requiresAcknowledgement").GetBoolean());
    }

    [Fact]
    public async Task A_glossary_change_that_adds_a_finding_invalidates_the_acknowledgement()
    {
        var (f, admin, q) = await SetupAsync("Небото е високо 5 км.", "The heavens are 7 km high.");
        using var _ = f;
        Assert.Equal(HttpStatusCode.OK, (await Ack(admin, q)).StatusCode);
        Assert.False((await Checks(admin, q)).GetProperty("requiresAcknowledgement").GetBoolean());

        await NewTermAsync(admin, "небо", "sky");
        var checks = await Checks(admin, q);
        Assert.True(checks.GetProperty("requiresAcknowledgement").GetBoolean());
        Assert.Contains(checks.GetProperty("findings").EnumerateArray(), x => x.GetProperty("kind").GetString() == "glossary" && x.GetProperty("severity").GetString() == "warning");
        await AssertUnacknowledged(await Check(admin, q));
    }

    [Fact]
    public async Task Editing_the_source_adds_a_source_changed_warning_and_leaves_the_translation_status_alone()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnRight);
        using var _ = f;
        Assert.Equal(HttpStatusCode.OK, (await Check(admin, q)).StatusCode); // en: founder_checked
        (await SaveMk(admin, q, MkSized, title: "Висина на планина")).EnsureSuccessStatusCode(); // mk revision 2

        var checks = await Checks(admin, q);
        Assert.Equal(2, checks.GetProperty("sourceRevision").GetInt32());
        var finding = Assert.Single(checks.GetProperty("findings").EnumerateArray());
        Assert.Equal("source_changed", finding.GetProperty("kind").GetString());
        Assert.Equal("warning", finding.GetProperty("severity").GetString());
        Assert.Equal("warning", checks.GetProperty("maxSeverity").GetString());

        var detail = await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}");
        var en = detail.GetProperty("translations").EnumerateArray().Single(t => t.GetProperty("locale").GetString() == "en");
        Assert.Equal("founder_checked", en.GetProperty("status").GetString()); // not reset (founder decision 3)

        // saving the translation again records that it was made against revision 2
        (await SaveEn(admin, q, EnRight)).EnsureSuccessStatusCode();
        Assert.Equal(0, (await Checks(admin, q)).GetProperty("findings").GetArrayLength());
    }

    [Fact]
    public async Task Changing_sources_does_not_raise_a_false_source_changed_warning_on_an_in_sync_translation()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnRight);
        using var _ = f;
        Assert.Equal(HttpStatusCode.OK, (await Check(admin, q, "mk")).StatusCode); // mk leaves machine_draft, so a change bumps its revision
        Assert.Equal(HttpStatusCode.OK, (await Check(admin, q)).StatusCode);

        (await admin.PostAsJsonAsync($"{Base}/cms/questions/{q}/sources", new { citation = "ESA", url = "https://www.esa.int/", dateChecked = "2026-12-02" })).EnsureSuccessStatusCode();

        var checks = await Checks(admin, q);
        Assert.Equal(2, checks.GetProperty("sourceRevision").GetInt32()); // the source revision did move...
        Assert.Equal(0, checks.GetProperty("findings").GetArrayLength());   // ...but that is not a text edit
    }

    [Fact]
    public async Task A_translation_already_behind_the_source_keeps_its_warning_when_sources_change()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnRight);
        using var _ = f;
        (await SaveMk(admin, q, MkSized, title: "Висина на планина")).EnsureSuccessStatusCode(); // mk rev 2, en still saw rev 1
        Assert.Equal(HttpStatusCode.OK, (await Check(admin, q, "mk")).StatusCode);

        (await admin.PostAsJsonAsync($"{Base}/cms/questions/{q}/sources", new { citation = "ESA", url = "https://www.esa.int/", dateChecked = "2026-12-02" })).EnsureSuccessStatusCode();

        var finding = Assert.Single((await Checks(admin, q)).GetProperty("findings").EnumerateArray());
        Assert.Equal("source_changed", finding.GetProperty("kind").GetString());
    }

    [Fact]
    public async Task A_translation_saved_before_the_source_existed_is_flagged_once_the_source_is_written()
    {
        var f = new ContentApiFactory();
        using var _ = f;
        var admin = await f.AdminAsync();
        var q = await NewQuestionAsync(admin);
        (await SaveEn(admin, q, EnRight)).EnsureSuccessStatusCode();
        (await SaveMk(admin, q, MkSized)).EnsureSuccessStatusCode();

        var finding = Assert.Single((await Checks(admin, q)).GetProperty("findings").EnumerateArray());
        Assert.Equal("source_changed", finding.GetProperty("kind").GetString());

        (await SaveEn(admin, q, EnRight)).EnsureSuccessStatusCode();
        Assert.Equal(0, (await Checks(admin, q)).GetProperty("findings").GetArrayLength());
    }

    [Fact]
    public async Task Only_reviewers_can_acknowledge_or_edit_the_glossary_but_authors_can_read_them()
    {
        var (f, admin, q) = await SetupAsync(MkSized, EnWrong);
        using var _ = f;
        var author = await f.StaffAsync("author", "Author");
        var termId = await NewTermAsync(admin, "небо", "sky");

        Assert.Equal(HttpStatusCode.OK, (await author.GetAsync($"{Base}/cms/questions/{q}/translations/en/checks")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await author.GetAsync($"{Base}/cms/glossary")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Ack(author, q)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await author.PostAsJsonAsync($"{Base}/cms/glossary", new { mkTerm = "x", enAccepted = new[] { "y" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await author.PutAsJsonAsync($"{Base}/cms/glossary/{termId}", new { mkTerm = "x", enAccepted = new[] { "y" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await author.PostAsync($"{Base}/cms/glossary/{termId}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().GetAsync($"{Base}/cms/glossary")).StatusCode);

        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        Assert.Equal(HttpStatusCode.OK, (await Ack(reviewer, q)).StatusCode);
    }

    private static async Task<Guid> NewTermAsync(HttpClient c, string mk, string en, string matchMode = "prefix")
    {
        var r = await c.PostAsJsonAsync($"{Base}/cms/glossary", new { mkTerm = mk, enAccepted = new[] { en }, matchMode, note = "test" });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<IdDto>())!.Id;
    }

    [Fact]
    public async Task Glossary_terms_can_be_created_updated_and_deactivated_but_never_deleted()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var id = await NewTermAsync(admin, "Небо", "sky");

        var created = (await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/glossary"))!.Single();
        Assert.Equal("Небо", created.GetProperty("mkTerm").GetString());
        Assert.Equal("sky", created.GetProperty("enAccepted")[0].GetString());
        Assert.Equal("prefix", created.GetProperty("matchMode").GetString());
        Assert.True(created.GetProperty("active").GetBoolean());

        // unique, case-insensitively; validation
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"{Base}/cms/glossary", new { mkTerm = "небО", enAccepted = new[] { "heaven" } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}/cms/glossary", new { mkTerm = "", enAccepted = new[] { "x" } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}/cms/glossary", new { mkTerm = "а", enAccepted = Array.Empty<string>() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}/cms/glossary", new { mkTerm = "а", enAccepted = new[] { " " } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}/cms/glossary", new { mkTerm = "а", enAccepted = new[] { "a" }, matchMode = "regex" })).StatusCode);

        var updated = await admin.PutAsJsonAsync($"{Base}/cms/glossary/{id}", new { mkTerm = "небо", enAccepted = new[] { "sky", "heavens" }, matchMode = "exact", note = "n" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var body = await updated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.GetProperty("enAccepted").GetArrayLength());
        Assert.Equal("exact", body.GetProperty("matchMode").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{Base}/cms/glossary/{Guid.NewGuid()}", new { mkTerm = "x", enAccepted = new[] { "y" } })).StatusCode);

        // a deactivated term no longer produces findings; it stays listed and can be reactivated
        var q = await NewQuestionAsync(admin);
        (await SaveMk(admin, q, "Небо е сино.")).EnsureSuccessStatusCode();
        (await SaveEn(admin, q, "It is blue.")).EnsureSuccessStatusCode();
        Assert.Contains((await Checks(admin, q)).GetProperty("findings").EnumerateArray(), x => x.GetProperty("kind").GetString() == "glossary");
        var deactivated = await admin.PostAsync($"{Base}/cms/glossary/{id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        Assert.False((await deactivated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("active").GetBoolean());
        Assert.Equal(0, (await Checks(admin, q)).GetProperty("findings").GetArrayLength());
        Assert.Single((await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/glossary"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"{Base}/cms/glossary/{Guid.NewGuid()}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Base}/cms/glossary/{id}", new { mkTerm = "небо", enAccepted = new[] { "sky" }, active = true })).StatusCode);
        Assert.Contains((await Checks(admin, q)).GetProperty("findings").EnumerateArray(), x => x.GetProperty("kind").GetString() == "glossary");
    }
}
