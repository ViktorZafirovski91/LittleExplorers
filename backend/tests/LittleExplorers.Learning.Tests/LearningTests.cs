using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Services;
using LittleExplorers.Modules.Learning.Data;
using LittleExplorers.Modules.Learning.Domain;
using LittleExplorers.Modules.Learning.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Learning.Tests;

public sealed class LearningTests(LearningApiFactory factory) : IClassFixture<LearningApiFactory>
{
    private const string Api = "/api/v1/learning/profiles";
    private static readonly Guid Q1 = Guid.NewGuid();
    private static readonly Guid Q2 = Guid.NewGuid();

    private static Dictionary<string, object?> Ev(string type, Guid question, Action<Dictionary<string, object?>>? tweak = null)
    {
        var e = new Dictionary<string, object?>
        {
            ["id"] = Guid.NewGuid(), ["type"] = type, ["questionId"] = question, ["language"] = "mk",
            ["occurredAt"] = DateTimeOffset.UtcNow.AddSeconds(-5),
        };
        tweak?.Invoke(e);
        return e;
    }

    private static Dictionary<string, object?> Quiz(Guid question, int correct, int total) =>
        Ev("quiz_completed", question, e => { e["correct"] = correct; e["total"] = total; });

    private static Task<HttpResponseMessage> Send(HttpClient c, Guid profile, params Dictionary<string, object?>[] events) =>
        c.PostAsJsonAsync($"{Api}/{profile}/events", new { events });

    private static async Task<JsonElement> ProgressAsync(HttpClient c, Guid profile) =>
        (await c.GetFromJsonAsync<JsonElement>($"{Api}/{profile}/progress"));

    private static JsonElement Question(JsonElement progress, Guid question) =>
        progress.GetProperty("questions").EnumerateArray().Single(q => q.GetProperty("questionId").GetGuid() == question);

    private async Task<(HttpClient Client, Guid Profile)> ParentWithProfileAsync()
    {
        var client = await factory.SignedInParentAsync();
        return (client, await LearningApiFactory.CreateProfileAsync(client));
    }

    [Fact] // F04-R7: meaningfully viewed is the client's flag; a plain open does not count
    public async Task Open_counts_but_only_a_flagged_open_is_meaningfully_viewed()
    {
        var (c, p) = await ParentWithProfileAsync();
        var res = await Send(c, p, Ev("question_opened", Q1), Ev("question_opened", Q2, e => e["meaningfullyViewed"] = true));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var progress = await ProgressAsync(c, p);
        Assert.Equal(2, progress.GetProperty("totals").GetProperty("questionsOpened").GetInt32());
        Assert.Equal(1, progress.GetProperty("totals").GetProperty("questionsMeaningfullyViewed").GetInt32());
        Assert.Equal(JsonValueKind.Null, Question(progress, Q1).GetProperty("meaningfullyViewedAt").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, Question(progress, Q2).GetProperty("meaningfullyViewedAt").ValueKind);
        Assert.Equal(1, Question(progress, Q1).GetProperty("openCount").GetInt32());
    }

    [Fact] // ADR-0007 open question 1 (c): starting the quiz counts as meaningful
    public async Task Starting_a_quiz_marks_the_question_meaningfully_viewed()
    {
        var (c, p) = await ParentWithProfileAsync();
        await Send(c, p, Ev("question_opened", Q1), Ev("quiz_started", Q1));
        var q = Question(await ProgressAsync(c, p), Q1);
        Assert.NotEqual(JsonValueKind.Null, q.GetProperty("meaningfullyViewedAt").ValueKind);
        Assert.Equal(1, q.GetProperty("openCount").GetInt32());
    }

    [Fact] // related opens count as opens and carry the source question
    public async Task Related_open_requires_the_source_question_and_counts_as_an_open()
    {
        var (c, p) = await ParentWithProfileAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(c, p, Ev("related_question_opened", Q2))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(c, p, Ev("related_question_opened", Q2, e => e["fromQuestionId"] = Q1))).StatusCode);
        Assert.Equal(1, Question(await ProgressAsync(c, p), Q2).GetProperty("openCount").GetInt32());
    }

    [Fact] // F04-R5 / acceptance 3: quiz result stored, best and latest kept, retake allowed
    public async Task Quiz_results_keep_attempts_best_and_latest()
    {
        var (c, p) = await ParentWithProfileAsync();
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-10);
        await Send(c, p, Quiz(Q1, 2, 3));
        await Send(c, p, Ev("quiz_completed", Q1, e => { e["correct"] = 3; e["total"] = 3; e["occurredAt"] = t0.AddMinutes(1); }));
        await Send(c, p, Ev("quiz_completed", Q1, e => { e["correct"] = 1; e["total"] = 3; e["occurredAt"] = DateTimeOffset.UtcNow.AddSeconds(-1); }));

        var progress = await ProgressAsync(c, p);
        var quiz = Question(progress, Q1).GetProperty("quiz");
        Assert.Equal(3, quiz.GetProperty("attempts").GetInt32());
        Assert.Equal(3, quiz.GetProperty("total").GetInt32());
        Assert.Equal(3, quiz.GetProperty("bestCorrect").GetInt32());
        Assert.Equal(1, quiz.GetProperty("latestCorrect").GetInt32());
        Assert.Equal(1, progress.GetProperty("totals").GetProperty("quizzesCompleted").GetInt32());
        Assert.Equal(3, progress.GetProperty("totals").GetProperty("quizAttempts").GetInt32());
    }

    [Fact] // out-of-order upload (offline queue): the newest result is "latest", whatever the arrival order
    public async Task Latest_result_follows_event_time_not_arrival_order()
    {
        var (c, p) = await ParentWithProfileAsync();
        await Send(c, p, Ev("quiz_completed", Q1, e => { e["correct"] = 3; e["total"] = 3; e["occurredAt"] = DateTimeOffset.UtcNow.AddMinutes(-1); }));
        await Send(c, p, Ev("quiz_completed", Q1, e => { e["correct"] = 0; e["total"] = 3; e["occurredAt"] = DateTimeOffset.UtcNow.AddMinutes(-30); }));
        var quiz = Question(await ProgressAsync(c, p), Q1).GetProperty("quiz");
        Assert.Equal(3, quiz.GetProperty("latestCorrect").GetInt32());
        Assert.Equal(3, quiz.GetProperty("bestCorrect").GetInt32());
    }

    [Fact] // F05: latestQuizAt is the newest quiz_completed time, independent of arrival order and of question opens
    public async Task LatestQuizAt_is_the_newest_quiz_completion_time()
    {
        var (c, p) = await ParentWithProfileAsync();
        var newest = DateTimeOffset.UtcNow.AddMinutes(-5);
        await Send(c, p, Ev("quiz_completed", Q1, e => { e["correct"] = 3; e["total"] = 3; e["occurredAt"] = newest; }));
        await Send(c, p, Ev("quiz_completed", Q1, e => { e["correct"] = 0; e["total"] = 3; e["occurredAt"] = DateTimeOffset.UtcNow.AddMinutes(-60); }));
        await Send(c, p, Ev("question_opened", Q1, e => e["occurredAt"] = DateTimeOffset.UtcNow.AddMinutes(-1)));
        await Send(c, p, Ev("question_opened", Q2));

        var progress = await ProgressAsync(c, p);
        var at = Question(progress, Q1).GetProperty("quiz").GetProperty("latestQuizAt").GetDateTimeOffset();
        Assert.True(Math.Abs((at - newest).TotalSeconds) < 1, $"latestQuizAt {at} should be {newest}");
        Assert.False(Question(progress, Q2).TryGetProperty("quiz", out var none) && none.ValueKind != JsonValueKind.Null); // no quiz, no timestamp
    }

    [Fact] // a quiz that changed size between releases restarts "best"
    public async Task Best_restarts_when_the_quiz_size_changes()
    {
        var (c, p) = await ParentWithProfileAsync();
        await Send(c, p, Ev("quiz_completed", Q1, e => { e["correct"] = 3; e["total"] = 3; e["occurredAt"] = DateTimeOffset.UtcNow.AddMinutes(-2); }));
        await Send(c, p, Ev("quiz_completed", Q1, e => { e["correct"] = 1; e["total"] = 4; e["occurredAt"] = DateTimeOffset.UtcNow.AddMinutes(-1); }));
        var quiz = Question(await ProgressAsync(c, p), Q1).GetProperty("quiz");
        Assert.Equal(4, quiz.GetProperty("total").GetInt32());
        Assert.Equal(1, quiz.GetProperty("bestCorrect").GetInt32());
    }

    [Fact] // ADR-0007 section 4: idempotent per event id
    public async Task Repeated_events_are_duplicates_and_change_nothing()
    {
        var (c, p) = await ParentWithProfileAsync();
        var open = Ev("question_opened", Q1);
        var first = await (await Send(c, p, open, open)).Content.ReadFromJsonAsync<JsonElement>(); // duplicate inside one batch
        Assert.Equal(1, first.GetProperty("accepted").GetInt32());
        Assert.Equal(1, first.GetProperty("duplicates").GetInt32());

        var again = await Send(c, p, open);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var body = await again.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, body.GetProperty("accepted").GetInt32());
        Assert.Equal(1, body.GetProperty("duplicates").GetInt32());
        Assert.Equal(1, Question(await ProgressAsync(c, p), Q1).GetProperty("openCount").GetInt32());
    }

    [Fact] // clocks are not trusted: never in the future, not older than the allowed window
    public async Task Client_timestamps_are_clamped()
    {
        var (c, p) = await ParentWithProfileAsync();
        await Send(c, p,
            Ev("question_opened", Q1, e => e["occurredAt"] = DateTimeOffset.UtcNow.AddYears(5)),
            Ev("question_opened", Q2, e => e["occurredAt"] = DateTimeOffset.UtcNow.AddYears(-5)));
        using var scope = factory.Services.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<LearningDb>().ProgressEvents.Where(e => e.ProfileId == p).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.True(r.OccurredAt <= r.ReceivedAt));
        Assert.All(rows, r => Assert.True(r.OccurredAt >= r.ReceivedAt.AddDays(-EventValidator.MaxEventAgeDays).AddSeconds(-1)));
    }

    public static IEnumerable<object[]> InvalidBatches() =>
    [
        [new Dictionary<string, object?>[] { Ev("search", Q1) }],                                                  // not in the closed list
        [new Dictionary<string, object?>[] { Ev("question_opened", Q1, e => e["language"] = "Macedonian words") }], // not a language code
        [new Dictionary<string, object?>[] { Ev("question_opened", Q1, e => e["questionId"] = Guid.Empty) }],
        [new Dictionary<string, object?>[] { Ev("question_opened", Q1, e => e.Remove("occurredAt")) }],
        [new Dictionary<string, object?>[] { Ev("question_opened", Q1, e => e["correct"] = 1) }],                  // field not allowed for the type
        [new Dictionary<string, object?>[] { Ev("quiz_started", Q1, e => e["meaningfullyViewed"] = true) }],
        [new Dictionary<string, object?>[] { Ev("question_opened", Q1, e => e["fromQuestionId"] = Q2) }],
        [new Dictionary<string, object?>[] { Ev("quiz_completed", Q1) }],                                          // score missing
        [new Dictionary<string, object?>[] { Quiz(Q1, 4, 3) }],                                                    // correct > total
        [new Dictionary<string, object?>[] { Quiz(Q1, -1, 3) }],
        [new Dictionary<string, object?>[] { Quiz(Q1, 0, 0) }],
        [new Dictionary<string, object?>[] { Quiz(Q1, 1, 51) }],
        [new Dictionary<string, object?>[] { Ev("question_opened", Q1, e => e["id"] = null) }],
        [Enumerable.Range(0, 51).Select(_ => Ev("question_opened", Q1)).ToArray()],                                 // batch limit is 50
    ];

    [Theory] // F04-R10, acceptance 6: closed schema; one bad event rejects the whole batch
    [MemberData(nameof(InvalidBatches))]
    public async Task Invalid_events_are_rejected_and_nothing_is_stored(Dictionary<string, object?>[] events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var (c, p) = await ParentWithProfileAsync();
        var res = await Send(c, p, [Ev("question_opened", Q2), .. events]);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Empty((await ProgressAsync(c, p)).GetProperty("questions").EnumerateArray());
    }

    [Fact] // an empty or missing batch is a 400
    public async Task Empty_batches_are_rejected()
    {
        var (c, p) = await ParentWithProfileAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync($"{Api}/{p}/events", new { events = Array.Empty<object>() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync($"{Api}/{p}/events", new { })).StatusCode);
    }

    [Theory] // unknown properties (free text, names, location, search terms) are refused by the contract
    [InlineData("note")]
    [InlineData("searchQuery")]
    [InlineData("displayName")]
    [InlineData("location")]
    public async Task Unknown_properties_are_rejected(string extra)
    {
        var (c, p) = await ParentWithProfileAsync();
        var res = await Send(c, p, Ev("question_opened", Q1, e => e[extra] = "anything a child typed"));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var top = await c.PostAsJsonAsync($"{Api}/{p}/events", new { events = new[] { Ev("question_opened", Q1) }, extra = "x" });
        Assert.Equal(HttpStatusCode.BadRequest, top.StatusCode);
        Assert.Empty((await ProgressAsync(c, p)).GetProperty("questions").EnumerateArray());
    }

    [Fact] // ADR-0003 style: a foreign profile id is indistinguishable from a missing one
    public async Task Another_familys_profile_and_anonymous_callers_are_refused()
    {
        var (mine, myProfile) = await ParentWithProfileAsync();
        var (other, _) = await ParentWithProfileAsync();
        var missing = Guid.NewGuid();

        foreach (var profile in new[] { myProfile, missing })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Send(other, profile, Ev("question_opened", Q1))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Api}/{profile}/progress")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Api}/{profile}/favorites")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsync($"{Api}/{profile}/favorites/{Q1}", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Api}/{profile}/favorites/{Q1}")).StatusCode);
        }
        Assert.Empty((await ProgressAsync(mine, myProfile)).GetProperty("questions").EnumerateArray());

        var anon = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync($"{Api}/{myProfile}/progress")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(anon, myProfile, Ev("question_opened", Q1))).StatusCode);
    }

    [Fact] // F04-R6, acceptance 4: add and remove are idempotent, the list is per profile
    public async Task Favourites_are_idempotent_and_per_profile()
    {
        var c = await factory.SignedInParentAsync();
        var a = await LearningApiFactory.CreateProfileAsync(c);
        var b = await LearningApiFactory.CreateProfileAsync(c);

        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsync($"{Api}/{a}/favorites/{Q1}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsync($"{Api}/{a}/favorites/{Q1}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsync($"{Api}/{a}/favorites/{Q2}", null)).StatusCode);

        var list = await c.GetFromJsonAsync<JsonElement>($"{Api}/{a}/favorites");
        Assert.Equal(2, list.GetProperty("items").GetArrayLength());
        Assert.Equal(0, (await c.GetFromJsonAsync<JsonElement>($"{Api}/{b}/favorites")).GetProperty("items").GetArrayLength());
        Assert.Equal(2, (await ProgressAsync(c, a)).GetProperty("totals").GetProperty("favorites").GetInt32());

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"{Api}/{a}/favorites/{Q1}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"{Api}/{a}/favorites/{Q1}")).StatusCode);
        Assert.Equal(1, (await c.GetFromJsonAsync<JsonElement>($"{Api}/{a}/favorites")).GetProperty("items").GetArrayLength());
    }

    [Fact] // storage per child stays bounded
    public async Task Favourites_have_an_upper_limit()
    {
        var (c, p) = await ParentWithProfileAsync();
        for (var i = 0; i < LearningApiFactory.FavoriteLimit; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsync($"{Api}/{p}/favorites/{Guid.NewGuid()}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await c.PutAsync($"{Api}/{p}/favorites/{Guid.NewGuid()}", null)).StatusCode);
    }

    [Fact] // a favourite_added event is analytics only: it neither creates progress nor a favourite
    public async Task Favourite_added_event_does_not_touch_progress()
    {
        var (c, p) = await ParentWithProfileAsync();
        Assert.Equal(HttpStatusCode.OK, (await Send(c, p, Ev("favorite_added", Q1))).StatusCode);
        var progress = await ProgressAsync(c, p);
        Assert.Empty(progress.GetProperty("questions").EnumerateArray());
        Assert.Equal(0, progress.GetProperty("totals").GetProperty("favorites").GetInt32());
    }

    [Fact] // F04 data model: unknown or archived question ids are stored without error
    public async Task Unknown_question_ids_are_accepted()
    {
        var (c, p) = await ParentWithProfileAsync();
        Assert.Equal(HttpStatusCode.OK, (await Send(c, p, Ev("question_opened", Guid.NewGuid()))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsync($"{Api}/{p}/favorites/{Guid.NewGuid()}", null)).StatusCode);
    }

    [Fact] // ADR-0003: deleting a profile deletes its learning data, and only its own
    public async Task Deleting_a_profile_erases_its_learning_data()
    {
        var c = await factory.SignedInParentAsync();
        var gone = await LearningApiFactory.CreateProfileAsync(c);
        var kept = await LearningApiFactory.CreateProfileAsync(c);
        foreach (var p in new[] { gone, kept })
        {
            await Send(c, p, Ev("question_opened", Q1), Quiz(Q1, 1, 2));
            await c.PutAsync($"{Api}/{p}/favorites/{Q1}", null);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/v1/profiles/{gone}")).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LearningDb>();
        Assert.False(await db.ProgressEvents.AnyAsync(e => e.ProfileId == gone));
        Assert.False(await db.QuestionProgress.AnyAsync(e => e.ProfileId == gone));
        Assert.False(await db.Favorites.AnyAsync(e => e.ProfileId == gone));
        Assert.True(await db.ProgressEvents.AnyAsync(e => e.ProfileId == kept));
        Assert.True(await db.QuestionProgress.AnyAsync(e => e.ProfileId == kept));
        Assert.True(await db.Favorites.AnyAsync(e => e.ProfileId == kept));
    }

    [Fact] // F04-R10 + ADR-0003: the 30-day account purge also removes learning data
    public async Task Account_purge_erases_learning_data()
    {
        var c = await factory.SignedInParentAsync();
        var p = await LearningApiFactory.CreateProfileAsync(c);
        await Send(c, p, Ev("question_opened", Q1, e => e["meaningfullyViewed"] = true), Quiz(Q1, 2, 2));
        await c.PutAsync($"{Api}/{p}/favorites/{Q2}", null);
        Assert.Equal(HttpStatusCode.Accepted,
            (await c.PostAsJsonAsync("/api/v1/family/delete", new { password = LearningApiFactory.Password })).StatusCode);

        using var scope = factory.Services.CreateScope();
        var learning = scope.ServiceProvider.GetRequiredService<LearningDb>();
        Assert.True(await learning.QuestionProgress.AnyAsync(x => x.ProfileId == p));
        var purger = scope.ServiceProvider.GetRequiredService<AccountPurger>();
        Assert.Equal(0, await purger.PurgeAsync(DateTimeOffset.UtcNow.AddDays(29)));          // grace period: nothing is touched
        Assert.True(await learning.QuestionProgress.AnyAsync(x => x.ProfileId == p));
        Assert.Equal(1, await purger.PurgeAsync(DateTimeOffset.UtcNow.AddDays(31)));
        Assert.False(await scope.ServiceProvider.GetRequiredService<IdentityDb>().ChildProfiles.AnyAsync(x => x.Id == p));
        Assert.False(await learning.ProgressEvents.AnyAsync(x => x.ProfileId == p));
        Assert.False(await learning.QuestionProgress.AnyAsync(x => x.ProfileId == p));
        Assert.False(await learning.Favorites.AnyAsync(x => x.ProfileId == p));
    }

    [Fact] // ADR-0007 open question 8 (assumed 13 months): raw events expire, aggregates and favourites stay
    public async Task Raw_events_expire_after_the_retention_period()
    {
        var (c, p) = await ParentWithProfileAsync();
        await Send(c, p, Ev("question_opened", Q1));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LearningDb>();
        var purger = scope.ServiceProvider.GetRequiredService<EventRetentionPurger>();

        Assert.Equal(0, await purger.PurgeAsync(DateTimeOffset.UtcNow.AddMonths(12)));
        Assert.True(await db.ProgressEvents.AnyAsync(e => e.ProfileId == p));
        Assert.True(await purger.PurgeAsync(DateTimeOffset.UtcNow.AddMonths(14)) >= 1);
        Assert.False(await db.ProgressEvents.AnyAsync(e => e.ProfileId == p));
        Assert.True(await db.QuestionProgress.AnyAsync(e => e.ProfileId == p));
    }
}
