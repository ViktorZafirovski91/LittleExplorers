using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LittleExplorers.Modules.Media.Data;
using LittleExplorers.Modules.Media.Domain;
using LittleExplorers.Modules.Media.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Content.Tests;

/// <summary>Rights/expiry review of the media register (F02-R6, ADR-0012): read-only listing, windows, exclusions, ordering, cap, auth.</summary>
public sealed class RightsReviewTests
{
    private const string Url = "/api/v1/cms/media/rights-review";
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }

    private static readonly DateTimeOffset Now = new(2026, 6, 15, 23, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 6, 15);

    private static MediaAsset Asset(string source, DateOnly? expires, string status = MediaStatuses.Active, bool rights = true, int n = 0) => new()
    {
        Id = Guid.NewGuid(), StorageKey = $"k{Guid.NewGuid():N}", ContentSha256 = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
        SizeBytes = 10, Format = "png", Width = 8, Height = 8, SourceType = source, Status = status, ExpiresOn = expires,
        Author = rights ? "Ana" : null, Licence = rights ? "App use" : null, Territory = rights ? "world" : null, AgreementRef = rights ? $"AG-{n}" : null,
        CreatedAt = Now.AddMinutes(n), UpdatedAt = Now,
    };

    private static async Task<(MediaDb Db, SqliteConnection Conn)> NewDbAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var db = new MediaDb(new DbContextOptionsBuilder<MediaDb>().UseSqlite(conn).Options);
        await db.Database.EnsureCreatedAsync();
        return (db, conn);
    }

    [Fact]
    public async Task Classifies_filters_and_orders_with_a_fixed_clock()
    {
        var (db, conn) = await NewDbAsync();
        await using var _ = conn; await using var __ = db;
        var expired = Asset("licensed", Today.AddDays(-3), n: 1);
        var today = Asset("commissioned", Today, n: 2);
        var soon = Asset("licensed", Today.AddDays(30), n: 3);
        var edge = Asset("licensed", Today.AddDays(60), n: 4);
        var outside = Asset("licensed", Today.AddDays(61), n: 5);
        var noExpiry = Asset("licensed", null, n: 6);
        var withdrawn = Asset("licensed", Today.AddDays(-9), MediaStatuses.Withdrawn, n: 7);
        var incomplete = Asset("commissioned", null, rights: false, n: 8);
        var placeholder = Asset("placeholder", null, rights: false, n: 9);
        db.MediaAssets.AddRange(expired, today, soon, edge, outside, noExpiry, withdrawn, incomplete, placeholder);
        await db.SaveChangesAsync();

        var result = await new RightsReview(db, new FixedClock(Now)).RunAsync(60);

        Assert.Equal(Today, result.Today); // UTC date, not shifted by the late hour
        Assert.False(result.Truncated);
        Assert.Equal([expired.Id, today.Id, soon.Id, edge.Id, incomplete.Id], result.Items.Select(i => i.Id));
        Assert.Equal([-3, 0, 30, 60], result.Items.Take(4).Select(i => i.DaysLeft!.Value));
        Assert.Equal(["expired", "expiring_soon", "expiring_soon", "expiring_soon", "incomplete_rights"], result.Items.Select(i => i.Flag));
        Assert.Equal(["author", "licence", "territory", "agreementRef"], result.Items[4].MissingFields);
        Assert.Null(result.Items[4].DaysLeft);

        var narrow = await new RightsReview(db, new FixedClock(Now)).RunAsync(1);
        Assert.Equal([expired.Id, today.Id, incomplete.Id], narrow.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Missing_rights_are_always_reported_whatever_the_date_flag()
    {
        var (db, conn) = await NewDbAsync();
        await using var _ = conn; await using var __ = db;
        var expiredMissing = Asset("licensed", Today.AddDays(-4), rights: false, n: 1);
        var outsideMissing = Asset("commissioned", Today.AddDays(200), rights: false, n: 2);
        var soonMissing = Asset("licensed", Today.AddDays(5), rights: false, n: 3);
        db.MediaAssets.AddRange(expiredMissing, outsideMissing, soonMissing);
        await db.SaveChangesAsync();

        var result = await new RightsReview(db, new FixedClock(Now)).RunAsync(60);

        Assert.Equal([expiredMissing.Id, soonMissing.Id, outsideMissing.Id], result.Items.Select(i => i.Id));
        Assert.Equal(["expired", "expiring_soon", "incomplete_rights"], result.Items.Select(i => i.Flag));
        Assert.Equal([-4, 5, 200], result.Items.Select(i => i.DaysLeft!.Value));
        Assert.All(result.Items, i => Assert.Equal(["author", "licence", "territory", "agreementRef"], i.MissingFields));
    }

    [Fact]
    public async Task Caps_the_list_and_reports_truncation()
    {
        var (db, conn) = await NewDbAsync();
        await using var _ = conn; await using var __ = db;
        for (var i = 0; i < RightsReview.Cap + 3; i++) db.MediaAssets.Add(Asset("licensed", Today.AddDays(1), n: i));
        await db.SaveChangesAsync();
        var result = await new RightsReview(db, new FixedClock(Now)).RunAsync(30);
        Assert.True(result.Truncated);
        Assert.Equal(RightsReview.Cap, result.Items.Count);
    }

    [Fact]
    public async Task Endpoint_needs_staff_validates_the_window_and_lists_without_changing_anything()
    {
        using var f = new ContentApiFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await f.ParentAsync()).GetAsync(Url)).StatusCode);

        // Wide margins (10+ days from every window edge) so a UTC-midnight rollover between here and the server cannot change the result.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Guid expired, soon, later, withdrawn;
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MediaDb>();
            var a = Asset("licensed", today.AddDays(-10), n: 1); var b = Asset("licensed", today.AddDays(20), n: 2);
            var c = Asset("licensed", today.AddDays(200), n: 3); var d = Asset("licensed", today.AddDays(-5), MediaStatuses.Withdrawn, n: 4);
            (expired, soon, later, withdrawn) = (a.Id, b.Id, c.Id, d.Id);
            db.MediaAssets.AddRange(a, b, c, d);
            await db.SaveChangesAsync();
        }

        var author = await f.StaffAsync("reader", "Author");
        foreach (var bad in new[] { 0, -1, 366 })
            Assert.Equal(HttpStatusCode.BadRequest, (await author.GetAsync($"{Url}?withinDays={bad}")).StatusCode);

        var ids = async (string q) =>
        {
            var response = await author.GetAsync(Url + q);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return doc.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();
        };
        Assert.Equal([expired, soon], await ids(string.Empty)); // default 60 days
        Assert.Equal([expired], await ids("?withinDays=5"));
        Assert.Equal([expired, soon, later], await ids("?withinDays=365"));
        Assert.DoesNotContain(withdrawn, await ids("?withinDays=365"));

        var list = await (await f.AdminAsync()).GetFromJsonAsync<JsonElement>("/api/v1/cms/media");
        Assert.Equal(4, list.GetArrayLength()); // review changed nothing
    }
}
