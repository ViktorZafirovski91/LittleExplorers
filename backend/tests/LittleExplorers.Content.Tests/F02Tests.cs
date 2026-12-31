using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Content.Tests;

public sealed class F02Tests
{
    private const string Base = "/api/v1";

    private static object Translation(string title = "Зошто е небото сино?", string method = "original", string objective = "Разбирање на расејувањето на светлината",
        object[]? quiz = null, string? engine = null) => new
    {
        title, shortAnswer = "Затоа што сината светлина се расејува најмногу.",
        level5To7 = "Сончевата светлина има многу бои.", level8To10 = "Атмосферата ја расејува сината светлина повеќе.",
        level11To12 = "Рејлиевото расејување зависи од бранова должина.", learningObjective = objective, method, engine,
        quiz = quiz ?? [new { kind = "true_false", prompt = "Небото е сино поради расејување.", options = new[] { "Точно", "Неточно" }, correctIndex = 0 }],
    };

    private static async Task<T> Json<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>())!;

    private static async Task<Guid> NewCategoryAsync(HttpClient reviewer, string slug = "space")
    {
        var r = await reviewer.PostAsJsonAsync($"{Base}/cms/categories", new { slug, sortOrder = 1 });
        r.EnsureSuccessStatusCode();
        var id = (await Json<IdDto>(r)).Id;
        (await reviewer.PutAsJsonAsync($"{Base}/cms/categories/{id}/translations/mk", new { name = "Вселена" })).EnsureSuccessStatusCode();
        (await reviewer.PutAsJsonAsync($"{Base}/cms/categories/{id}/translations/en", new { name = "Universe" })).EnsureSuccessStatusCode();
        return id;
    }

    private static async Task<Guid> NewQuestionAsync(HttpClient author, Guid categoryId, bool withSource = true)
    {
        var r = await author.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId, tags = new[] { "sky" }, ageBands = new[] { "5-7", "8-10" }, isFree = true });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var id = (await Json<IdDto>(r)).Id;
        if (withSource)
            (await author.PostAsJsonAsync($"{Base}/cms/questions/{id}/sources", new { citation = "NASA Space Place: Why is the sky blue?", url = "https://spaceplace.nasa.gov/blue-sky/", dateChecked = "2026-12-01" }))
                .EnsureSuccessStatusCode();
        return id;
    }

    private static Task<HttpResponseMessage> Save(HttpClient c, Guid q, string locale, object body) => c.PutAsJsonAsync($"{Base}/cms/questions/{q}/translations/{locale}", body);
    private static Task<HttpResponseMessage> Check(HttpClient c, Guid q, string locale) => c.PostAsync($"{Base}/cms/questions/{q}/translations/{locale}/check", null);
    private static Task<HttpResponseMessage> Approve(HttpClient c, Guid q, string locale) => c.PostAsync($"{Base}/cms/questions/{q}/translations/{locale}/approve", null);
    private static Task<HttpResponseMessage> Publish(HttpClient c, string lang) => c.PostAsync($"{Base}/cms/releases/{lang}", null);

    private static async Task ApproveFullyAsync(HttpClient author, HttpClient reviewer, Guid q, string locale, object body)
    {
        (await Save(author, q, locale, body)).EnsureSuccessStatusCode();
        (await Check(reviewer, q, locale)).EnsureSuccessStatusCode();
        (await Approve(reviewer, q, locale)).EnsureSuccessStatusCode();
    }

    [Fact] // access control
    public async Task Only_signed_in_staff_can_use_the_cms_and_only_admins_create_staff()
    {
        using var f = new ContentApiFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().GetAsync($"{Base}/cms/categories")).StatusCode);

        // a parent account (no staff role) is forbidden
        var parent = f.CreateClient();
        await parent.PostAsJsonAsync($"{Base}/auth/register", new { email = "p@example.test", password = ContentApiFactory.Password, acceptTerms = true, policyVersion = "v1" });
        var author = await f.StaffAsync("author", "Author");
        Assert.Equal(HttpStatusCode.Forbidden, (await author.PostAsJsonAsync($"{Base}/admin/staff", new { email = "x@example.test", password = ContentApiFactory.Password, roles = new[] { "Author" } })).StatusCode);

        var admin = await f.AdminAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}/admin/staff", new { email = "y@example.test", password = ContentApiFactory.Password, roles = new[] { "Superuser" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"{Base}/admin/staff", new { email = "author@example.test", password = ContentApiFactory.Password, roles = new[] { "Author" } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await author.GetAsync($"{Base}/cms/categories")).StatusCode);
    }

    [Fact] // each role gets only its own powers
    public async Task Roles_limit_who_can_write_review_and_publish()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var author = await f.StaffAsync("author", "Author");
        var publisher = await f.StaffAsync("publisher", "Publisher");
        var cat = await NewCategoryAsync(admin);

        Assert.Equal(HttpStatusCode.Forbidden, (await author.PostAsJsonAsync($"{Base}/cms/categories", new { slug = "x", sortOrder = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await publisher.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId = cat, tags = Array.Empty<string>(), ageBands = new[] { "5-7" }, isFree = false })).StatusCode);
        var q = await NewQuestionAsync(author, cat);
        (await Save(author, q, "mk", Translation())).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await Check(author, q, "mk")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Publish(author, "mk")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Publish(publisher, "mk")).StatusCode); // allowed role, but nothing approved yet
    }

    [Fact] // acceptance 1
    public async Task An_author_can_save_a_question_with_three_levels_sources_and_a_quiz_as_draft()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var author = await f.StaffAsync("author", "Author");
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(author, cat);
        var saved = await Save(author, q, "mk", Translation());
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var detail = await author.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}");
        var t = detail.GetProperty("translations")[0];
        Assert.Equal("machine_draft", t.GetProperty("status").GetString());
        Assert.Equal(1, t.GetProperty("revision").GetInt32());
        Assert.Equal(1, t.GetProperty("quiz").GetArrayLength());
        Assert.Equal(1, detail.GetProperty("sources").GetArrayLength());
        Assert.False(string.IsNullOrWhiteSpace(t.GetProperty("level11To12").GetString()));
    }

    [Fact] // acceptance 2: no skipping steps
    public async Task A_translation_cannot_be_approved_without_being_checked_first()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        await Save(admin, q, "mk", Translation());
        Assert.Equal(HttpStatusCode.Conflict, (await Approve(admin, q, "mk")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Check(admin, q, "mk")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Check(admin, q, "mk")).StatusCode); // cannot check twice
        Assert.Equal(HttpStatusCode.OK, (await Approve(admin, q, "mk")).StatusCode);
    }

    [Fact]
    public async Task Review_needs_a_source_and_a_learning_objective()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var noSource = await NewQuestionAsync(admin, cat, withSource: false);
        await Save(admin, noSource, "mk", Translation());
        Assert.Equal(HttpStatusCode.BadRequest, (await Check(admin, noSource, "mk")).StatusCode);

        var noObjective = await NewQuestionAsync(admin, cat);
        await Save(admin, noObjective, "mk", Translation(objective: ""));
        Assert.Equal(HttpStatusCode.BadRequest, (await Check(admin, noObjective, "mk")).StatusCode);
    }

    [Fact] // independence principle
    public async Task The_author_cannot_approve_their_own_text_while_another_reviewer_exists()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var reviewer = await f.StaffAsync("reviewer", "Reviewer"); // a second reviewer now exists
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        await Save(reviewer, q, "mk", Translation());
        Assert.Equal(HttpStatusCode.OK, (await Check(reviewer, q, "mk")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Approve(reviewer, q, "mk")).StatusCode); // author = reviewer
        Assert.Equal(HttpStatusCode.OK, (await Approve(admin, q, "mk")).StatusCode);            // someone else may
    }

    [Fact] // D4: independence covers source and metadata changes, not only the text author
    public async Task Whoever_last_changed_the_sources_or_metadata_cannot_approve_while_another_reviewer_exists()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        await Save(admin, q, "mk", Translation());
        Assert.Equal(HttpStatusCode.OK, (await Check(admin, q, "mk")).StatusCode);

        // the reviewer changes the metadata: the text goes back to review, and the reviewer is now a contributor
        var meta = new { categoryId = cat, tags = new[] { "sky" }, ageBands = new[] { "11-12" }, isFree = true };
        Assert.Equal(HttpStatusCode.NoContent, (await reviewer.PutAsJsonAsync($"{Base}/cms/questions/{q}", meta)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Check(admin, q, "mk")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Approve(reviewer, q, "mk")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Approve(admin, q, "mk")).StatusCode); // admin wrote the text
        // a third person, neither author nor changer, is allowed
        var other = await f.StaffAsync("other", "Reviewer");
        Assert.Equal(HttpStatusCode.OK, (await Approve(other, q, "mk")).StatusCode);
    }

    [Fact] // the sole-reviewer waiver is recorded
    public async Task A_sole_reviewer_may_self_approve_and_it_is_recorded_as_such()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync(); // the only Reviewer/Admin
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        await ApproveFullyAsync(admin, admin, q, "mk", Translation());
        var revisions = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/questions/{q}/translations/mk/revisions");
        Assert.Equal(["created", "checked", "self_approved"], revisions!.Select(r => r.GetProperty("action").GetString()).ToArray());
    }

    [Fact] // acceptance 7
    public async Task Revision_history_shows_who_did_what_and_when()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var author = await f.StaffAsync("author", "Author");
        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(author, cat);
        await ApproveFullyAsync(author, reviewer, q, "mk", Translation());
        var rows = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/questions/{q}/translations/mk/revisions");
        Assert.Equal(["created", "checked", "approved"], rows!.Select(r => r.GetProperty("action").GetString()).ToArray());
        Assert.Equal("author@example.test", rows![0].GetProperty("actorName").GetString());
        Assert.Equal("reviewer@example.test", rows[1].GetProperty("actorName").GetString());
        Assert.Equal("reviewer@example.test", rows[2].GetProperty("actorName").GetString());
        Assert.All(rows, r => Assert.True(r.GetProperty("at").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddMinutes(-5)));
        Assert.Equal("Зошто е небото сино?", rows[0].GetProperty("snapshot").GetProperty("title").GetString());
        var detail = await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}");
        var t = detail.GetProperty("translations")[0];
        Assert.Equal(rows[1].GetProperty("actorId").GetGuid(), t.GetProperty("checkedById").GetGuid());
        Assert.Equal(rows[2].GetProperty("actorId").GetGuid(), t.GetProperty("approvedById").GetGuid());
        Assert.NotEqual(JsonValueKind.Null, t.GetProperty("checkedAt").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, t.GetProperty("approvedAt").ValueKind);
    }

    [Fact] // corrections re-enter review
    public async Task Editing_an_approved_translation_sends_it_back_to_draft_and_out_of_the_next_release()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        await ApproveFullyAsync(admin, reviewer, q, "mk", Translation());
        Assert.Equal(HttpStatusCode.OK, (await Publish(admin, "mk")).StatusCode);

        await Save(admin, q, "mk", Translation(title: "Зошто небото е сино?"));
        var detail = await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}");
        var t = detail.GetProperty("translations")[0];
        Assert.Equal("machine_draft", t.GetProperty("status").GetString());
        Assert.Equal(2, t.GetProperty("revision").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await Publish(admin, "mk")).StatusCode); // nothing approved any more
    }

    [Fact] // D5: no identical releases
    public async Task Publishing_with_nothing_new_is_refused_instead_of_minting_an_identical_version()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        await ApproveFullyAsync(admin, admin, q, "mk", Translation());
        Assert.Equal(HttpStatusCode.OK, (await Publish(admin, "mk")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Publish(admin, "mk")).StatusCode);
        var list = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/releases");
        Assert.Single(list!);

        // a real change publishes again
        await ApproveFullyAsync(admin, admin, q, "mk", Translation(title: "Зошто небото е сино?"));
        Assert.Equal(HttpStatusCode.OK, (await Publish(admin, "mk")).StatusCode);
    }

    [Fact] // acceptance 2 with a fixture + acceptance 5
    public async Task Releases_contain_only_approved_text_are_versioned_and_older_ones_stay_available()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        var publisher = await f.StaffAsync("publisher", "Publisher");
        var cat = await NewCategoryAsync(admin);

        var approvedQ = await NewQuestionAsync(admin, cat);
        await ApproveFullyAsync(admin, reviewer, approvedQ, "mk", Translation(title: "ОДОБРЕНО-МК"));
        await Save(admin, approvedQ, "en", Translation(title: "CHECKED-ONLY-EN", method: "machine", engine: "engine-a"));
        await Check(reviewer, approvedQ, "en"); // founder_checked but NOT approved

        var draftQ = await NewQuestionAsync(admin, cat);
        await Save(admin, draftQ, "mk", Translation(title: "ЧЕРНОВА-МК"));

        var v1 = await Json<ReleaseDto>(await Publish(publisher, "mk"));
        Assert.Equal(1, v1.Version);
        var anon = f.CreateClient(); // public, no token
        var body1 = await (await anon.GetAsync($"{Base}/content/releases/mk/1")).Content.ReadAsStringAsync();
        Assert.Contains("ОДОБРЕНО-МК", body1, StringComparison.Ordinal);
        Assert.DoesNotContain("ЧЕРНОВА-МК", body1, StringComparison.Ordinal);
        Assert.DoesNotContain("CHECKED-ONLY-EN", body1, StringComparison.Ordinal);
        Assert.Contains("Вселена", body1, StringComparison.Ordinal);   // approved category name
        Assert.Contains("spaceplace.nasa.gov", body1, StringComparison.Ordinal); // sources travel with the content

        // English has nothing approved: no release, and the checked text never leaks
        Assert.Equal(HttpStatusCode.Conflict, (await Publish(publisher, "en")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"{Base}/content/releases/en/latest")).StatusCode);

        // approve the second one and publish v2; v1 is unchanged and still served
        await Check(reviewer, draftQ, "mk");
        await Approve(reviewer, draftQ, "mk");
        var v2 = await Json<ReleaseDto>(await Publish(publisher, "mk"));
        Assert.Equal(2, v2.Version);
        Assert.NotEqual(v1.Checksum, v2.Checksum);
        Assert.Equal(body1, await (await anon.GetAsync($"{Base}/content/releases/mk/1")).Content.ReadAsStringAsync());
        var latest = await anon.GetAsync($"{Base}/content/releases/mk/latest");
        Assert.Contains("ЧЕРНОВА-МК", await latest.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(2, (await anon.GetFromJsonAsync<JsonElement[]>($"{Base}/content/releases/mk"))!.Length);
    }

    [Fact]
    public async Task Public_releases_support_etag_revalidation()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        await ApproveFullyAsync(admin, admin, q, "mk", Translation());
        var release = await Json<ReleaseDto>(await Publish(admin, "mk"));
        var anon = f.CreateClient();
        var first = await anon.GetAsync($"{Base}/content/releases/mk/latest");
        // the anonymous view is the catalog, so its ETag is the catalog checksum (the full payload's is on /full)
        Assert.Equal($"\"{release.CatalogChecksum}\"", first.Headers.ETag!.Tag);
        var request = new HttpRequestMessage(HttpMethod.Get, $"{Base}/content/releases/mk/latest");
        request.Headers.IfNoneMatch.ParseAdd(first.Headers.ETag.Tag);
        Assert.Equal(HttpStatusCode.NotModified, (await anon.SendAsync(request)).StatusCode);
    }

    [Fact] // pins the exact 409 problem bodies so the shared conflict helper stays byte-identical
    public async Task Conflict_responses_keep_their_exact_status_title_and_detail()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        (await admin.PostAsync($"{Base}/cms/questions/{q}/archive", null)).EnsureSuccessStatusCode();

        var dup = await admin.PostAsJsonAsync($"{Base}/cms/categories", new { slug = "space", sortOrder = 1 });
        var edit = await admin.PutAsJsonAsync($"{Base}/cms/questions/{q}", new { categoryId = cat, tags = new[] { "sky" }, ageBands = new[] { "5-7" }, isFree = true });
        foreach (var (r, detail) in new[] { (dup, "A category with this slug already exists."), (edit, "Archived questions cannot be edited.") })
        {
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            var j = await r.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(409, j.GetProperty("status").GetInt32());
            Assert.Equal("Conflict", j.GetProperty("title").GetString());
            Assert.Equal(detail, j.GetProperty("detail").GetString());
        }
    }

    [Fact]
    public async Task Archived_questions_are_left_out_and_cannot_be_edited()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var keep = await NewQuestionAsync(admin, cat);
        var drop = await NewQuestionAsync(admin, cat);
        await ApproveFullyAsync(admin, admin, keep, "mk", Translation(title: "ЗАДРЖИ"));
        await ApproveFullyAsync(admin, admin, drop, "mk", Translation(title: "АРХИВИРАНО"));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"{Base}/cms/questions/{drop}/archive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Save(admin, drop, "mk", Translation())).StatusCode);

        await Publish(admin, "mk");
        var body = await (await f.CreateClient().GetAsync($"{Base}/content/releases/mk/latest")).Content.ReadAsStringAsync();
        Assert.Contains("ЗАДРЖИ", body, StringComparison.Ordinal);
        Assert.DoesNotContain("АРХИВИРАНО", body, StringComparison.Ordinal);
        // still listed (not deleted) when asked for
        var all = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/questions?includeArchived=true");
        Assert.Contains(all!, q => q.GetProperty("archived").GetBoolean());
    }

    [Fact] // D6
    public async Task Duplicate_tags_and_age_bands_are_rejected()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId = cat, tags = Array.Empty<string>(), ageBands = new[] { "5-7", "5-7" }, isFree = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId = cat, tags = new[] { "sky", "Sky" }, ageBands = new[] { "5-7" }, isFree = true })).StatusCode);
    }

    [Fact] // D3: archiving is an unreviewed removal of approved content, so it needs review rights and leaves a trace
    public async Task Archiving_needs_reviewer_rights_and_is_recorded_in_the_history()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var author = await f.StaffAsync("author", "Author");
        var publisher = await f.StaffAsync("publisher", "Publisher");
        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(author, cat);
        await ApproveFullyAsync(author, reviewer, q, "mk", Translation());

        Assert.Equal(HttpStatusCode.Forbidden, (await author.PostAsync($"{Base}/cms/questions/{q}/archive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await publisher.PostAsync($"{Base}/cms/questions/{q}/archive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().PostAsync($"{Base}/cms/questions/{q}/archive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reviewer.PostAsync($"{Base}/cms/questions/{Guid.NewGuid()}/archive", null)).StatusCode);
        Assert.False((await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}")).GetProperty("archived").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await reviewer.PostAsync($"{Base}/cms/questions/{q}/archive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await reviewer.PostAsync($"{Base}/cms/questions/{q}/archive", null)).StatusCode); // repeat adds nothing
        var rows = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/questions/{q}/translations/mk/revisions");
        Assert.Equal(["created", "checked", "approved", "archived"], rows!.Select(r => r.GetProperty("action").GetString()).ToArray());
        Assert.Equal("reviewer", rows!.Last().GetProperty("actorName").GetString()!.Split('@')[0]);
    }

    [Fact] // restore: same rights as archive, back into releases, recorded in the history
    public async Task Restoring_needs_reviewer_rights_returns_the_question_to_releases_and_is_recorded()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var author = await f.StaffAsync("author", "Author");
        var publisher = await f.StaffAsync("publisher", "Publisher");
        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(author, cat);
        await ApproveFullyAsync(author, reviewer, q, "mk", Translation(title: "ВРАТЕНО"));
        Assert.Equal(HttpStatusCode.NoContent, (await reviewer.PostAsync($"{Base}/cms/questions/{q}/archive", null)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await author.PostAsync($"{Base}/cms/questions/{q}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await publisher.PostAsync($"{Base}/cms/questions/{q}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().PostAsync($"{Base}/cms/questions/{q}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reviewer.PostAsync($"{Base}/cms/questions/{Guid.NewGuid()}/restore", null)).StatusCode);
        Assert.True((await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}")).GetProperty("archived").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await reviewer.PostAsync($"{Base}/cms/questions/{q}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await reviewer.PostAsync($"{Base}/cms/questions/{q}/restore", null)).StatusCode); // repeat adds nothing
        var detail = await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}");
        Assert.False(detail.GetProperty("archived").GetBoolean());
        Assert.Equal("approved", detail.GetProperty("translations")[0].GetProperty("status").GetString()); // status kept
        var rows = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/questions/{q}/translations/mk/revisions");
        Assert.Equal(["created", "checked", "approved", "archived", "restored"], rows!.Select(r => r.GetProperty("action").GetString()).ToArray());
        Assert.Equal("reviewer", rows!.Last().GetProperty("actorName").GetString()!.Split('@')[0]);

        Assert.Equal(HttpStatusCode.OK, (await Save(author, q, "mk", Translation(title: "ВРАТЕНО 2"))).StatusCode); // editable again
        await Publish(admin, "mk");
    }

    [Fact] // restoring does not change an unarchived question's history
    public async Task Restoring_a_question_that_is_not_archived_changes_nothing()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        await ApproveFullyAsync(admin, admin, q, "mk", Translation());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"{Base}/cms/questions/{q}/restore", null)).StatusCode);
        var rows = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/questions/{q}/translations/mk/revisions");
        Assert.DoesNotContain(rows!, r => r.GetProperty("action").GetString() == "restored");
    }

    [Fact] // D1: simultaneous first saves of the same translation must lose with 409, never 500
    public async Task Simultaneous_first_saves_of_a_translation_never_return_500()
    {
        using var f = new ContentApiFactory([], fileBacked: true); // real concurrent connections, as in production
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Save(admin, q, "mk", Translation())));
        var codes = results.Select(r => r.StatusCode).ToArray();
        Assert.All(codes, c => Assert.True(c is HttpStatusCode.OK or HttpStatusCode.Conflict, $"unexpected {c}"));
        Assert.Contains(HttpStatusCode.OK, codes);
        var rows = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/questions/{q}/translations/mk/revisions");
        Assert.Single(rows!, r => r.GetProperty("action").GetString() == "created");
    }

    [Fact] // D2: the CMS reads its capabilities from a read-only endpoint instead of probing write endpoints
    public async Task Auth_me_reports_the_roles_of_the_signed_in_user()
    {
        using var f = new ContentApiFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().GetAsync($"{Base}/auth/me")).StatusCode);
        var both = await f.StaffAsync("both", "Reviewer", "Publisher");
        var me = await both.GetFromJsonAsync<JsonElement>($"{Base}/auth/me");
        Assert.Equal(["Publisher", "Reviewer"], me.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ToArray());
        var parent = await f.ParentAsync();
        Assert.Empty((await parent.GetFromJsonAsync<JsonElement>($"{Base}/auth/me")).GetProperty("roles").EnumerateArray());
    }

    [Fact]
    public async Task Invalid_content_is_rejected()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);

        Assert.Equal(HttpStatusCode.BadRequest, (await Save(admin, q, "mk", Translation(method: "machine"))).StatusCode);   // source language must be original
        Assert.Equal(HttpStatusCode.BadRequest, (await Save(admin, q, "en", Translation(method: "original"))).StatusCode);  // translation cannot be original
        Assert.Equal(HttpStatusCode.BadRequest, (await Save(admin, q, "fr", Translation())).StatusCode);                     // unsupported language
        Assert.Equal(HttpStatusCode.BadRequest, (await Save(admin, q, "mk", Translation(title: " "))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Save(admin, q, "mk",
            Translation(quiz: [new { kind = "multiple_choice", prompt = "?", options = new[] { "a", "b" }, correctIndex = 5 }]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}/cms/questions",
            new { categoryId = cat, tags = Array.Empty<string>(), ageBands = new[] { "3-4" }, isFree = false })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}/cms/questions",
            new { categoryId = Guid.NewGuid(), tags = Array.Empty<string>(), ageBands = new[] { "5-7" }, isFree = false })).StatusCode);
        var unknownField = await admin.PutAsync($"{Base}/cms/questions/{q}/translations/mk",
            new StringContent("""{"title":"x","bogus":1}""", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, unknownField.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Save(admin, Guid.NewGuid(), "mk", Translation())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}/cms/questions/{q}/sources", new { citation = "x", url = "javascript:alert(1)", dateChecked = "2026-12-01" })).StatusCode);
    }

    [Fact]
    public async Task The_last_source_cannot_be_removed_once_the_text_has_been_checked()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        await Save(admin, q, "mk", Translation());
        var sourceId = (await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}")).GetProperty("sources")[0].GetProperty("id").GetGuid();
        await Check(admin, q, "mk");
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"{Base}/cms/questions/{q}/sources/{sourceId}")).StatusCode);
        await admin.PostAsJsonAsync($"{Base}/cms/questions/{q}/sources", new { citation = "Second source", dateChecked = "2026-12-02" });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Base}/cms/questions/{q}/sources/{sourceId}")).StatusCode);
    }

    [Fact]
    public async Task Question_list_can_be_filtered_by_locale_and_status()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var a = await NewQuestionAsync(admin, cat);
        var b = await NewQuestionAsync(admin, cat);
        await Save(admin, a, "mk", Translation(title: "A"));
        await Save(admin, b, "mk", Translation(title: "B"));
        await Check(admin, b, "mk");
        var drafts = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/questions?locale=mk&status=machine_draft");
        var checkedOnes = await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/questions?locale=mk&status=founder_checked");
        Assert.Equal(a, drafts!.Single().GetProperty("id").GetGuid());
        Assert.Equal(b, checkedOnes!.Single().GetProperty("id").GetGuid());
    }


    // The CMS web app discovers a signed-in user's roles by POSTing an empty body to one endpoint per policy and reading
    // 400 (allowed) vs 403 (denied). That is only safe while validation rejects the empty body before anything is written.
    [Fact]
    public async Task Empty_posts_from_an_admin_are_rejected_with_400_and_create_nothing()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        foreach (var path in new[] { "/cms/questions", "/cms/categories", "/cms/releases/zz", "/admin/staff" })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Base}{path}", new { })).StatusCode);

        Assert.Equal("[]", (await (await admin.GetAsync($"{Base}/cms/questions")).Content.ReadAsStringAsync()).Trim());
        Assert.Equal("[]", (await (await admin.GetAsync($"{Base}/cms/categories")).Content.ReadAsStringAsync()).Trim());
        Assert.Equal("[]", (await (await admin.GetAsync($"{Base}/cms/releases")).Content.ReadAsStringAsync()).Trim());
    }

    [Fact] // a family account is not staff
    public async Task A_parent_account_cannot_reach_the_cms_or_admin_and_anonymous_cannot_write()
    {
        using var f = new ContentApiFactory();
        var parent = await f.ParentAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await parent.GetAsync($"{Base}/cms/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent.PostAsJsonAsync($"{Base}/admin/staff", new { email = "x@example.test", password = ContentApiFactory.Password, roles = new[] { "Admin" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Publish(parent, "mk")).StatusCode);

        var anon = f.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync($"{Base}/cms/categories", new { slug = "x", sortOrder = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Publish(anon, "mk")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync($"{Base}/admin/staff", new { email = "x@example.test", password = ContentApiFactory.Password, roles = new[] { "Admin" } })).StatusCode);
    }

    [Fact] // sources and metadata are part of what was approved
    public async Task Changing_sources_or_metadata_after_approval_sends_the_text_back_to_review()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        var cat = await NewCategoryAsync(admin);

        async Task<(Guid Q, JsonElement Detail)> ApprovedAsync(string slug)
        {
            var c = slug == "space" ? cat : await NewCategoryAsync(admin, slug);
            var q = await NewQuestionAsync(admin, c);
            await ApproveFullyAsync(admin, reviewer, q, "mk", Translation());
            return (q, default);
        }
        async Task<string> StatusAsync(Guid q) =>
            (await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q}")).GetProperty("translations")[0].GetProperty("status").GetString()!;

        // adding a source
        var (q1, _) = await ApprovedAsync("space");
        Assert.Equal("approved", await StatusAsync(q1));
        (await admin.PostAsJsonAsync($"{Base}/cms/questions/{q1}/sources", new { citation = "Another source", dateChecked = "2026-12-02" })).EnsureSuccessStatusCode();
        Assert.Equal("machine_draft", await StatusAsync(q1));

        // removing a source
        var (q2, _) = await ApprovedAsync("other");
        var src = (await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q2}")).GetProperty("sources")[0].GetProperty("id").GetGuid();
        (await admin.PostAsJsonAsync($"{Base}/cms/questions/{q2}/sources", new { citation = "Second", dateChecked = "2026-12-02" })).EnsureSuccessStatusCode();
        await ApproveFullyAsync(admin, reviewer, q2, "mk", Translation());
        Assert.Equal("approved", await StatusAsync(q2));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Base}/cms/questions/{q2}/sources/{src}")).StatusCode);
        Assert.Equal("machine_draft", await StatusAsync(q2));

        // metadata (age bands) change; an unchanged update must NOT reset
        var (q3, _) = await ApprovedAsync("third");
        var same = new { categoryId = (await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{q3}")).GetProperty("categoryId").GetGuid(), tags = new[] { "sky" }, ageBands = new[] { "5-7", "8-10" }, isFree = true };
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"{Base}/cms/questions/{q3}", same)).StatusCode);
        Assert.Equal("approved", await StatusAsync(q3));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"{Base}/cms/questions/{q3}", new { same.categoryId, same.tags, ageBands = new[] { "11-12" }, same.isFree })).StatusCode);
        Assert.Equal("machine_draft", await StatusAsync(q3));

        // and none of the reset text reaches a release
        Assert.Equal(HttpStatusCode.Conflict, (await Publish(admin, "mk")).StatusCode);
    }

    [Fact] // unapproved quiz text must never leak
    public async Task The_quiz_of_an_unapproved_translation_is_not_in_a_release()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        var cat = await NewCategoryAsync(admin);
        var approved = await NewQuestionAsync(admin, cat);
        var draft = await NewQuestionAsync(admin, cat);
        await ApproveFullyAsync(admin, reviewer, approved, "mk", Translation());
        (await Save(admin, draft, "mk", Translation(title: "Нацрт", quiz: [new { kind = "true_false", prompt = "TAJNO-ПРАШАЊЕ", options = new[] { "Точно", "Неточно" }, correctIndex = 0 }]))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await Publish(admin, "mk")).StatusCode);
        var body = await f.CreateClient().GetStringAsync($"{Base}/content/releases/mk/latest");
        Assert.DoesNotContain("TAJNO-ПРАШАЊЕ", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Нацрт", body, StringComparison.Ordinal);
    }

    [Fact] // ADR-0011: cumulative layers in the release
    public async Task The_release_carries_ordered_layers_next_to_levels_and_a_layer_on_every_quiz_item()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var reviewer = await f.StaffAsync("reviewer", "Reviewer");
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        await ApproveFullyAsync(admin, reviewer, q, "mk", Translation(quiz: [
            new { kind = "true_false", prompt = "Без слој?", options = new[] { "Точно", "Неточно" }, correctIndex = 0 }, // old shape: no layer
            new { kind = "true_false", prompt = "Слој 3?", options = new[] { "Точно", "Неточно" }, correctIndex = 1, layer = 3 }]));
        Assert.Equal(HttpStatusCode.OK, (await Publish(admin, "mk")).StatusCode);
        var body = await f.CreateClient().GetFromJsonAsync<JsonElement>($"{Base}/content/releases/mk/latest");
        var question = body.GetProperty("questions").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == q);

        var layers = question.GetProperty("layers").EnumerateArray().ToArray();
        Assert.Equal(new[] { "5-7", "8-10", "11-12" }, layers.Select(l => l.GetProperty("band").GetString()).ToArray());
        var levels = question.GetProperty("levels");
        Assert.Equal(levels.GetProperty("age5to7").GetString(), layers[0].GetProperty("text").GetString());
        Assert.Equal(levels.GetProperty("age8to10").GetString(), layers[1].GetProperty("text").GetString());
        Assert.Equal(levels.GetProperty("age11to12").GetString(), layers[2].GetProperty("text").GetString());
        Assert.Equal(new[] { 1, 3 }, question.GetProperty("quiz").EnumerateArray().Select(x => x.GetProperty("layer").GetInt32()).ToArray());
    }

    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public void A_stored_quiz_item_without_a_layer_reads_as_layer_1()
    {
        var item = JsonSerializer.Deserialize<LittleExplorers.Modules.Content.Services.QuizItem>(
            """{"kind":"true_false","prompt":"x","options":["a","b"],"correctIndex":0}""", WebJson)!;
        Assert.Equal(1, item.Layer);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public async Task A_quiz_layer_outside_1_to_3_is_rejected(int layer)
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        var r = await Save(admin, q, "mk", Translation(quiz: [new { kind = "true_false", prompt = "?", options = new[] { "a", "b" }, correctIndex = 0, layer }]));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("Quiz layer must be 1, 2 or 3.", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact] // approve and edit racing: the stale writer loses
    public async Task A_stale_write_to_a_translation_is_rejected_instead_of_silently_overwriting()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var cat = await NewCategoryAsync(admin);
        var q = await NewQuestionAsync(admin, cat);
        (await Save(admin, q, "mk", Translation())).EnsureSuccessStatusCode();

        using var a = f.NewContentDb();
        using var b = f.NewContentDb();
        var ta = await a.QuestionTranslations.SingleAsync(t => t.QuestionId == q);
        var tb = await b.QuestionTranslations.SingleAsync(t => t.QuestionId == q);
        ta.Status = LittleExplorers.Modules.Content.Domain.TranslationStatus.FounderChecked; ta.Revision++;
        await a.SaveChangesAsync();
        tb.Title = "Changed meanwhile"; tb.Revision++;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
    }

    private sealed record IdDto(Guid Id);
    private sealed record ReleaseDto(int Version, string Checksum, string CatalogChecksum);
}
