using System.Security.Claims;
using System.Text.Json;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using LittleExplorers.Modules.Content.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Content.Endpoints;

internal static class CmsEndpoints
{
    private static readonly string[] AgeBandValues = ["5-7", "8-10", "11-12"];

    public static void Map(IEndpointRouteBuilder routes)
    {
        var read = routes.MapGroup("/cms").RequireAuthorization(ContentModule.ReadPolicy);
        var write = routes.MapGroup("/cms").RequireAuthorization(ContentModule.WritePolicy);
        var review = routes.MapGroup("/cms").RequireAuthorization(ContentModule.ReviewPolicy);
        var publish = routes.MapGroup("/cms").RequireAuthorization(ContentModule.PublishPolicy);

        read.MapGet("/categories", ListCategories);
        review.MapPost("/categories", CreateCategory);
        review.MapPut("/categories/{id:guid}/translations/{locale}", SetCategoryName);

        read.MapGet("/questions", ListQuestions);
        read.MapGet("/questions/{id:guid}", GetQuestion);
        write.MapPost("/questions", CreateQuestion);
        write.MapPut("/questions/{id:guid}", UpdateQuestion);
        write.MapPost("/questions/{id:guid}/archive", Archive);

        write.MapPut("/questions/{id:guid}/translations/{locale}", SaveTranslation);
        review.MapPost("/questions/{id:guid}/translations/{locale}/check", Check);
        review.MapPost("/questions/{id:guid}/translations/{locale}/approve", Approve);
        read.MapGet("/questions/{id:guid}/translations/{locale}/revisions", Revisions);

        write.MapPost("/questions/{id:guid}/sources", AddSource);
        write.MapDelete("/questions/{id:guid}/sources/{sourceId:guid}", RemoveSource);

        publish.MapPost("/releases/{language}", Publish);
        read.MapGet("/releases", ListReleases);
    }

    private static Actor ActorOf(ClaimsPrincipal p) => new(
        Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!),
        p.FindFirstValue(ClaimTypes.Name) ?? p.FindFirstValue(ClaimTypes.Email) ?? "unknown",
        p.IsInRole(StaffRoles.Reviewer) || p.IsInRole(StaffRoles.Admin));

    private static IResult Map<T>(Outcome<T> o, Func<T, object> body) => o.Failure switch
    {
        Failure.None => Results.Ok(body(o.Value!)),
        Failure.NotFound => Results.NotFound(),
        Failure.Forbidden => Results.Problem(o.Error, statusCode: StatusCodes.Status403Forbidden),
        Failure.Conflict => Results.Problem(o.Error, statusCode: StatusCodes.Status409Conflict),
        _ => Results.Problem(o.Error, statusCode: StatusCodes.Status400BadRequest),
    };

    private static object TranslationView(QuestionTranslation t) => new
    {
        t.Locale, t.Title, t.ShortAnswer, t.Level5To7, t.Level8To10, t.Level11To12, t.LearningObjective,
        Quiz = JsonSerializer.Deserialize<JsonElement>(t.QuizJson),
        t.Method, t.Engine, Status = ToWire(t.Status), t.Revision, t.AuthorId, t.AuthorName,
        t.CheckedById, t.CheckedAt, t.ApprovedById, t.ApprovedAt, t.UpdatedAt,
    };

    internal static string ToWire(TranslationStatus s) => s switch
    {
        TranslationStatus.MachineDraft => "machine_draft",
        TranslationStatus.FounderChecked => "founder_checked",
        _ => "approved",
    };

    // ---- categories
    private static async Task<IResult> ListCategories(ContentDb db)
    {
        var cats = await db.Categories.AsNoTracking().ToListAsync();
        var names = await db.CategoryTranslations.AsNoTracking().ToListAsync();
        return Results.Ok(cats.OrderBy(c => c.SortOrder).ThenBy(c => c.Slug).Select(c => new
        {
            c.Id, c.Slug, c.SortOrder, Names = names.Where(n => n.CategoryId == c.Id).ToDictionary(n => n.Locale, n => n.Name),
        }));
    }

    private static async Task<IResult> CreateCategory(CategoryRequest req, ContentDb db)
    {
        if (string.IsNullOrWhiteSpace(req.Slug) || req.Slug.Length > 64 || !req.Slug.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-'))
            return Problems.Validation("slug", "Slug must be 1-64 characters: lower-case letters, digits and hyphens.");
        if (await db.Categories.AnyAsync(c => c.Slug == req.Slug))
            return Results.Problem("A category with this slug already exists.", statusCode: StatusCodes.Status409Conflict);
        var c = new Category { Id = Guid.NewGuid(), Slug = req.Slug, SortOrder = req.SortOrder };
        db.Categories.Add(c);
        await db.SaveChangesAsync();
        return Results.Created($"/api/v1/cms/categories/{c.Id}", new { c.Id, c.Slug, c.SortOrder });
    }

    private static async Task<IResult> SetCategoryName(Guid id, string locale, CategoryNameRequest req, ContentDb db, IOptions<ContentOptions> options)
    {
        if (!options.Value.Languages.Contains(locale)) return Problems.Validation("locale", "Unsupported language.");
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length > 100) return Problems.Validation("name", "Name is required (max 100 characters).");
        if (!await db.Categories.AnyAsync(c => c.Id == id)) return Results.NotFound();
        var t = await db.CategoryTranslations.FirstOrDefaultAsync(x => x.CategoryId == id && x.Locale == locale);
        if (t is null) db.CategoryTranslations.Add(new CategoryTranslation { CategoryId = id, Locale = locale, Name = req.Name.Trim() });
        else t.Name = req.Name.Trim();
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    // ---- questions
    private static IResult? ValidateQuestion(QuestionRequest r)
    {
        var tags = r.Tags ?? [];
        if (tags.Length > 10 || tags.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 32 || t.Contains(',', StringComparison.Ordinal)))
            return Problems.Validation("tags", "At most 10 tags, each 1-32 characters without commas.");
        var bands = r.AgeBands ?? [];
        if (bands.Length == 0 || bands.Any(b => !AgeBandValues.Contains(b)))
            return Problems.Validation("ageBands", "Age bands must be a non-empty subset of 5-7, 8-10, 11-12.");
        return null;
    }

    private static async Task<IResult> CreateQuestion(QuestionRequest req, ClaimsPrincipal user, ContentDb db, TimeProvider clock)
    {
        if (ValidateQuestion(req) is { } bad) return bad;
        if (!await db.Categories.AnyAsync(c => c.Id == req.CategoryId)) return Problems.Validation("categoryId", "Unknown category.");
        var q = new Question
        {
            Id = Guid.NewGuid(), CategoryId = req.CategoryId, Tags = string.Join(',', req.Tags ?? []),
            AgeBands = string.Join(',', req.AgeBands!), IsFree = req.IsFree, CreatedBy = ActorOf(user).Id, CreatedAt = clock.GetUtcNow(),
        };
        db.Questions.Add(q);
        await db.SaveChangesAsync();
        return Results.Created($"/api/v1/cms/questions/{q.Id}", new { q.Id });
    }

    private static async Task<IResult> UpdateQuestion(Guid id, QuestionRequest req, ContentDb db)
    {
        if (ValidateQuestion(req) is { } bad) return bad;
        var q = await db.Questions.FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return Results.NotFound();
        if (q.Archived) return Results.Problem("Archived questions cannot be edited.", statusCode: StatusCodes.Status409Conflict);
        if (!await db.Categories.AnyAsync(c => c.Id == req.CategoryId)) return Problems.Validation("categoryId", "Unknown category.");
        q.CategoryId = req.CategoryId; q.Tags = string.Join(',', req.Tags ?? []); q.AgeBands = string.Join(',', req.AgeBands!); q.IsFree = req.IsFree;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> Archive(Guid id, ContentDb db)
    {
        var q = await db.Questions.FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return Results.NotFound();
        q.Archived = true; // archived, never deleted: progress records may refer to it
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> ListQuestions(ContentDb db, string? locale, string? status, bool? includeArchived)
    {
        var qs = await db.Questions.AsNoTracking().Where(q => includeArchived == true || !q.Archived).ToListAsync();
        var ts = await db.QuestionTranslations.AsNoTracking().ToListAsync();
        var rows = qs.OrderBy(q => q.CreatedAt).Select(q => new
        {
            q.Id, q.CategoryId, Tags = q.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries),
            AgeBands = q.AgeBands.Split(',', StringSplitOptions.RemoveEmptyEntries), q.IsFree, q.Archived,
            Translations = ts.Where(t => t.QuestionId == q.Id)
                .Select(t => new { t.Locale, Status = ToWire(t.Status), t.Title, t.Revision }).ToList(),
        });
        if (locale is not null) rows = rows.Where(r => r.Translations.Any(t => t.Locale == locale && (status is null || t.Status == status)));
        else if (status is not null) rows = rows.Where(r => r.Translations.Any(t => t.Status == status));
        return Results.Ok(rows.ToList());
    }

    private static async Task<IResult> GetQuestion(Guid id, ContentDb db)
    {
        var q = await db.Questions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return Results.NotFound();
        var ts = await db.QuestionTranslations.AsNoTracking().Where(t => t.QuestionId == id).ToListAsync();
        var ss = await db.SourceReferences.AsNoTracking().Where(s => s.QuestionId == id).ToListAsync();
        return Results.Ok(new
        {
            q.Id, q.CategoryId, Tags = q.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries),
            AgeBands = q.AgeBands.Split(',', StringSplitOptions.RemoveEmptyEntries), q.IsFree, q.Archived, q.CreatedAt,
            Translations = ts.Select(TranslationView),
            Sources = ss.OrderBy(s => s.DateChecked).Select(s => new { s.Id, s.Citation, s.Url, s.DateChecked }),
        });
    }

    // ---- translations and workflow
    private static async Task<IResult> SaveTranslation(
        Guid id, string locale, TranslationRequest req, ClaimsPrincipal user, TranslationWorkflow wf) =>
        Map(await wf.SaveAsync(id, locale, new TranslationInput(req.Title, req.ShortAnswer, req.Level5To7, req.Level8To10,
            req.Level11To12, req.LearningObjective, req.Method, req.Engine, req.Quiz), ActorOf(user)), TranslationView);

    private static async Task<IResult> Check(Guid id, string locale, ClaimsPrincipal user, TranslationWorkflow wf) =>
        Map(await wf.CheckAsync(id, locale, ActorOf(user)), TranslationView);

    private static async Task<IResult> Approve(Guid id, string locale, ClaimsPrincipal user, TranslationWorkflow wf) =>
        Map(await wf.ApproveAsync(id, locale, ActorOf(user)), TranslationView);

    private static async Task<IResult> Revisions(Guid id, string locale, ContentDb db)
    {
        var t = await db.QuestionTranslations.AsNoTracking().FirstOrDefaultAsync(x => x.QuestionId == id && x.Locale == locale);
        if (t is null) return Results.NotFound();
        var rows = await db.TranslationRevisions.AsNoTracking().Where(r => r.TranslationId == t.Id).ToListAsync();
        return Results.Ok(rows.OrderBy(r => r.At).ThenBy(r => r.Revision).Select(r => new
        {
            r.Revision, r.Action, r.ActorId, r.ActorName, r.At, Snapshot = JsonSerializer.Deserialize<JsonElement>(r.SnapshotJson),
        }));
    }

    // ---- sources
    private static async Task<IResult> AddSource(Guid id, SourceRequest req, ContentDb db)
    {
        if (string.IsNullOrWhiteSpace(req.Citation) || req.Citation.Length > 500) return Problems.Validation("citation", "Citation is required (max 500 characters).");
        if (req.Url is { Length: > 0 } url && (url.Length > 500 || !Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")))
            return Problems.Validation("url", "URL must be an absolute http(s) address.");
        if (!await db.Questions.AnyAsync(q => q.Id == id)) return Results.NotFound();
        var s = new SourceReference { Id = Guid.NewGuid(), QuestionId = id, Citation = req.Citation.Trim(), Url = req.Url, DateChecked = req.DateChecked };
        db.SourceReferences.Add(s);
        await db.SaveChangesAsync();
        return Results.Created($"/api/v1/cms/questions/{id}", new { s.Id });
    }

    private static async Task<IResult> RemoveSource(Guid id, Guid sourceId, ContentDb db)
    {
        var s = await db.SourceReferences.FirstOrDefaultAsync(x => x.Id == sourceId && x.QuestionId == id);
        if (s is null) return Results.NotFound();
        var remaining = await db.SourceReferences.CountAsync(x => x.QuestionId == id);
        var reviewed = await db.QuestionTranslations.AnyAsync(t => t.QuestionId == id && t.Status != TranslationStatus.MachineDraft);
        if (remaining == 1 && reviewed)
            return Results.Problem("The last source cannot be removed while checked or approved translations exist.", statusCode: StatusCodes.Status409Conflict);
        db.SourceReferences.Remove(s);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    // ---- releases
    private static async Task<IResult> Publish(string language, ClaimsPrincipal user, ReleasePublisher publisher, IOptions<ContentOptions> options)
    {
        if (!options.Value.Languages.Contains(language)) return Problems.Validation("language", "Unsupported language.");
        return Map(await publisher.PublishAsync(language, ActorOf(user)),
            r => new { r.Id, r.Language, r.Version, r.Checksum, r.CreatedAt, r.CreatedByName });
    }

    private static async Task<IResult> ListReleases(ContentDb db)
    {
        var rows = await db.ContentReleases.AsNoTracking().Select(r => new { r.Language, r.Version, r.Checksum, r.CreatedAt, r.CreatedByName }).ToListAsync();
        return Results.Ok(rows.OrderBy(r => r.Language).ThenBy(r => r.Version));
    }
}
