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
        review.MapPut("/categories/{id:guid}/cover-media", SetCoverMedia);

        read.MapGet("/questions", ListQuestions);
        read.MapGet("/questions/{id:guid}", GetQuestion);
        write.MapPost("/questions", CreateQuestion);
        write.MapPut("/questions/{id:guid}", UpdateQuestion);
        write.MapPut("/questions/{id:guid}/hero-media", SetHeroMedia);
        review.MapPost("/questions/{id:guid}/archive", Archive);
        review.MapPost("/questions/{id:guid}/restore", Restore);

        write.MapPut("/questions/{id:guid}/translations/{locale}", SaveTranslation);
        review.MapPost("/questions/{id:guid}/translations/{locale}/check", Check);
        review.MapPost("/questions/{id:guid}/translations/{locale}/approve", Approve);
        read.MapGet("/questions/{id:guid}/translations/{locale}/revisions", Revisions);
        read.MapGet("/questions/{id:guid}/translations/{locale}/checks", GetChecks);
        review.MapPost("/questions/{id:guid}/translations/{locale}/checks/acknowledge", AcknowledgeChecks);

        read.MapGet("/glossary", ListGlossary);
        review.MapPost("/glossary", CreateGlossaryTerm);
        review.MapPut("/glossary/{id:guid}", UpdateGlossaryTerm);
        review.MapPost("/glossary/{id:guid}/deactivate", DeactivateGlossaryTerm);

        write.MapPost("/questions/{id:guid}/sources", AddSource);
        write.MapDelete("/questions/{id:guid}/sources/{sourceId:guid}", RemoveSource);

        publish.MapPost("/releases/{language}", Publish);
        read.MapGet("/releases", ListReleases);
    }

    internal static Actor ActorOf(ClaimsPrincipal p) => new(
        Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!),
        p.FindFirstValue(ClaimTypes.Name) ?? p.FindFirstValue(ClaimTypes.Email) ?? "unknown",
        p.IsInRole(StaffRoles.Reviewer) || p.IsInRole(StaffRoles.Admin));

    private static IResult Map<T>(Outcome<T> o, Func<T, object> body) => o.Failure switch
    {
        Failure.None => Results.Ok(body(o.Value!)),
        Failure.NotFound => Results.NotFound(),
        Failure.Forbidden => Results.Problem(o.Error, statusCode: StatusCodes.Status403Forbidden),
        Failure.Conflict => Results.Problem(o.Error, statusCode: StatusCodes.Status409Conflict),
        Failure.ChecksUnacknowledged => Results.Problem(o.Error, statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?> { ["code"] = "checks_unacknowledged" }),
        _ => Results.Problem(o.Error, statusCode: StatusCodes.Status400BadRequest),
    };

    private static object TranslationView(QuestionTranslation t) => new
    {
        t.Locale, t.Title, t.ShortAnswer, t.Level5To7, t.Level8To10, t.Level11To12, t.LearningObjective,
        Quiz = JsonSerializer.Deserialize<JsonElement>(t.QuizJson),
        t.ImageAlt, t.ImageCaption,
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
            c.Id, c.Slug, c.SortOrder, c.CoverMediaId, Names = names.Where(n => n.CategoryId == c.Id).ToDictionary(n => n.Locale, n => n.Name),
            ImageAlts = names.Where(n => n.CategoryId == c.Id && n.ImageAlt != null).ToDictionary(n => n.Locale, n => n.ImageAlt),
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
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return Results.Problem("A category with this slug already exists.", statusCode: StatusCodes.Status409Conflict);
        }
        return Results.Created($"/api/v1/cms/categories/{c.Id}", new { c.Id, c.Slug, c.SortOrder });
    }

    private static async Task<IResult> SetCategoryName(Guid id, string locale, CategoryNameRequest req, ContentDb db, IOptions<ContentOptions> options)
    {
        if (!options.Value.Languages.Contains(locale)) return Problems.Validation("locale", "Unsupported language.");
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length > 100) return Problems.Validation("name", "Name is required (max 100 characters).");
        if ((req.ImageAlt?.Length ?? 0) > 200) return Problems.Validation("imageAlt", "Image alt text is too long (max 200 characters).");
        if (!await db.Categories.AnyAsync(c => c.Id == id)) return Results.NotFound();
        var t = await db.CategoryTranslations.FirstOrDefaultAsync(x => x.CategoryId == id && x.Locale == locale);
        // Alt text of the cover (ADR-0012): omitted keeps what is stored, empty clears it.
        var alt = req.ImageAlt is null ? null : string.IsNullOrWhiteSpace(req.ImageAlt) ? null : req.ImageAlt.Trim();
        if (t is null) db.CategoryTranslations.Add(new CategoryTranslation { CategoryId = id, Locale = locale, Name = req.Name.Trim(), ImageAlt = alt });
        else
        {
            t.Name = req.Name.Trim();
            if (req.ImageAlt is not null) t.ImageAlt = alt;
        }
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return Results.Problem("The name was changed by someone else. Try again.", statusCode: StatusCodes.Status409Conflict);
        }
        return Results.NoContent();
    }

    // ---- questions
    private static IResult? ValidateQuestion(QuestionRequest r)
    {
        var tags = r.Tags ?? [];
        if (tags.Distinct(StringComparer.OrdinalIgnoreCase).Count() != tags.Length)
            return Problems.Validation("tags", "Tags must not repeat.");
        if (tags.Length > 10 || tags.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 32 || t.Contains(',', StringComparison.Ordinal)))
            return Problems.Validation("tags", "At most 10 tags, each 1-32 characters without commas.");
        var bands = r.AgeBands ?? [];
        if (bands.Length == 0 || bands.Any(b => !AgeBandValues.Contains(b)) || bands.Distinct().Count() != bands.Length)
            return Problems.Validation("ageBands", "Age bands must be a non-empty subset of 5-7, 8-10, 11-12, each at most once.");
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

    private static async Task<IResult> UpdateQuestion(Guid id, QuestionRequest req, ClaimsPrincipal user, ContentDb db, TranslationWorkflow wf)
    {
        if (ValidateQuestion(req) is { } bad) return bad;
        var q = await db.Questions.FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return Results.NotFound();
        if (q.Archived) return Results.Problem("Archived questions cannot be edited.", statusCode: StatusCodes.Status409Conflict);
        if (!await db.Categories.AnyAsync(c => c.Id == req.CategoryId)) return Problems.Validation("categoryId", "Unknown category.");
        var tags = string.Join(',', req.Tags ?? []);
        var bands = string.Join(',', req.AgeBands!);
        var changed = q.CategoryId != req.CategoryId || q.Tags != tags || q.AgeBands != bands || q.IsFree != req.IsFree;
        q.CategoryId = req.CategoryId; q.Tags = tags; q.AgeBands = bands; q.IsFree = req.IsFree;
        // Metadata is part of what was approved: any real change sends the translations back to review.
        if (changed) await wf.ResetForChangeAsync(id, "metadata_changed", ActorOf(user));
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Results.Problem("The question was changed by someone else. Reload and try again.", statusCode: StatusCodes.Status409Conflict); }
        return Results.NoContent();
    }

    /// <summary>
    /// Attaches or removes the hero image. The image is part of what a reviewer approved (child-safety check, ADR-0012), so a real change
    /// puts the translations back into review, like any other metadata change.
    /// </summary>
    private static async Task<IResult> SetHeroMedia(Guid id, MediaRefRequest req, ClaimsPrincipal user, ContentDb db, IMediaAssetCatalog media, TranslationWorkflow wf)
    {
        var q = await db.Questions.FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return Results.NotFound();
        if (q.Archived) return Results.Problem("Archived questions cannot be edited.", statusCode: StatusCodes.Status409Conflict);
        if (await CheckMediaAsync(req.MediaId, media) is { } bad) return bad;
        if (q.HeroMediaId != req.MediaId)
        {
            q.HeroMediaId = req.MediaId;
            await wf.ResetForChangeAsync(id, "metadata_changed", ActorOf(user));
        }
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Results.Problem("The question was changed by someone else. Reload and try again.", statusCode: StatusCodes.Status409Conflict); }
        return Results.NoContent();
    }

    private static async Task<IResult> SetCoverMedia(Guid id, MediaRefRequest req, ContentDb db, IMediaAssetCatalog media)
    {
        var c = await db.Categories.FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return Results.NotFound();
        if (await CheckMediaAsync(req.MediaId, media) is { } bad) return bad;
        c.CoverMediaId = req.MediaId;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult?> CheckMediaAsync(Guid? mediaId, IMediaAssetCatalog media)
    {
        if (mediaId is not { } id) return null;
        var found = await media.GetAsync([id]);
        return found.TryGetValue(id, out var info) && info.IsActive ? null : Problems.Validation("mediaId", "Unknown or withdrawn image.");
    }

    private static async Task<IResult> Archive(Guid id, ClaimsPrincipal user, TranslationWorkflow wf)
    {
        var o = await wf.ArchiveAsync(id, ActorOf(user));
        return o.Ok ? Results.NoContent() : Map(o, _ => null!);
    }

    private static async Task<IResult> Restore(Guid id, ClaimsPrincipal user, TranslationWorkflow wf)
    {
        var o = await wf.RestoreAsync(id, ActorOf(user));
        return o.Ok ? Results.NoContent() : Map(o, _ => null!);
    }

    private static async Task<IResult> ListQuestions(ContentDb db, TranslationChecks checks, string? locale, string? status, bool? includeArchived)
    {
        TranslationStatus? wanted = null;
        if (status is not null)
        {
            wanted = status switch
            {
                "machine_draft" => TranslationStatus.MachineDraft,
                "founder_checked" => TranslationStatus.FounderChecked,
                "approved" => TranslationStatus.Approved,
                _ => null,
            };
            if (wanted is null) return Problems.Validation("status", "Status must be machine_draft, founder_checked or approved.");
        }
        var query = db.Questions.AsNoTracking().Where(q => includeArchived == true || !q.Archived);
        if (locale is not null || wanted is not null)
            query = query.Where(q => db.QuestionTranslations.Any(t => t.QuestionId == q.Id
                && (locale == null || t.Locale == locale) && (wanted == null || t.Status == wanted)));
        var qs = await query.Select(q => new { q.Id, q.CategoryId, q.Tags, q.AgeBands, q.IsFree, q.Archived, q.HeroMediaId, q.CreatedAt }).ToListAsync();
        var ids = qs.Select(q => q.Id).ToList();
        var ts = await db.QuestionTranslations.AsNoTracking().Where(t => ids.Contains(t.QuestionId))
            .ToListAsync();
        var summaries = await checks.SummariesAsync(ts);
        return Results.Ok(qs.OrderBy(q => q.CreatedAt).Select(q => new
        {
            q.Id, q.CategoryId, Tags = q.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries),
            AgeBands = q.AgeBands.Split(',', StringSplitOptions.RemoveEmptyEntries), q.IsFree, q.Archived, q.HeroMediaId,
            Translations = ts.Where(t => t.QuestionId == q.Id)
                .Select(t => new { t.Locale, Status = ToWire(t.Status), t.Title, t.Revision, Checks = summaries[t.Id] }).ToList(),
        }).ToList());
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
            AgeBands = q.AgeBands.Split(',', StringSplitOptions.RemoveEmptyEntries), q.IsFree, q.Archived, q.HeroMediaId, q.CreatedAt,
            Translations = ts.Select(TranslationView),
            Sources = ss.OrderBy(s => s.DateChecked).Select(s => new { s.Id, s.Citation, s.Url, s.DateChecked }),
        });
    }

    // ---- translations and workflow
    private static async Task<IResult> SaveTranslation(
        Guid id, string locale, TranslationRequest req, ClaimsPrincipal user, TranslationWorkflow wf) =>
        Map(await wf.SaveAsync(id, locale, new TranslationInput(req.Title, req.ShortAnswer, req.Level5To7, req.Level8To10,
            req.Level11To12, req.LearningObjective, req.Method, req.Engine, req.Quiz, req.ImageAlt, req.ImageCaption), ActorOf(user)), TranslationView);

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

    // ---- automatic checks (F02-R4, ADR-0006)
    private static async Task<IResult> GetChecks(Guid id, string locale, TranslationChecks checks)
    {
        var report = await checks.ReportAsync(id, locale);
        if (report is null) return Results.NotFound();
        return Results.Ok(report);
    }

    private static async Task<IResult> AcknowledgeChecks(Guid id, string locale, AcknowledgeRequest req, ClaimsPrincipal user, TranslationChecks checks) =>
        Map(await checks.AcknowledgeAsync(id, locale, req.Note, ActorOf(user)), r => r);

    private static object GlossaryView(GlossaryTerm g) => new
    {
        g.Id, g.MkTerm, EnAccepted = JsonSerializer.Deserialize<string[]>(g.EnAcceptedJson, TranslationWorkflow.Json) ?? [],
        g.MatchMode, g.Note, g.Active, g.UpdatedBy, g.UpdatedAt,
    };

    private static async Task<IResult> ListGlossary(ContentDb db)
    {
        var rows = await db.GlossaryTerms.AsNoTracking().ToListAsync();
        return Results.Ok(rows.OrderBy(g => g.MkTermKey, StringComparer.Ordinal).Select(GlossaryView));
    }

    /// <summary>Normalises and validates a glossary request into <paramref name="g"/>; returns an error result when invalid.</summary>
    private static IResult? ApplyGlossary(GlossaryTerm g, GlossaryRequest req)
    {
        var term = req.MkTerm?.Trim() ?? string.Empty;
        if (term.Length is 0 or > 100) return Problems.Validation("mkTerm", "The Macedonian term is required (max 100 characters).");
        var renderings = (req.EnAccepted ?? []).Select(r => r?.Trim() ?? string.Empty).ToArray();
        if (renderings.Length is 0 or > 10 || renderings.Any(r => r.Length is 0 or > 100))
            return Problems.Validation("enAccepted", "Give 1-10 accepted English renderings, each 1-100 characters.");
        var mode = req.MatchMode ?? GlossaryMatchModes.Exact;
        if (!GlossaryMatchModes.All.Contains(mode)) return Problems.Validation("matchMode", "Match mode must be exact or prefix.");
        if ((req.Note?.Length ?? 0) > 500) return Problems.Validation("note", "The note is too long (max 500 characters).");
        g.MkTerm = term;
        g.MkTermKey = term.ToLowerInvariant();
        g.EnAcceptedJson = JsonSerializer.Serialize(renderings.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), TranslationWorkflow.Json);
        g.MatchMode = mode;
        g.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        return null;
    }

    private static IResult DuplicateTerm() => Results.Problem("A glossary term with this Macedonian text already exists.", statusCode: StatusCodes.Status409Conflict);

    private static async Task<IResult> CreateGlossaryTerm(GlossaryRequest req, ClaimsPrincipal user, ContentDb db, TimeProvider clock)
    {
        var g = new GlossaryTerm { Id = Guid.NewGuid(), Active = true, UpdatedBy = ActorOf(user).Id, UpdatedAt = clock.GetUtcNow() };
        if (ApplyGlossary(g, req) is { } bad) return bad;
        if (await db.GlossaryTerms.AnyAsync(x => x.MkTermKey == g.MkTermKey)) return DuplicateTerm();
        db.GlossaryTerms.Add(g);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex)) { return DuplicateTerm(); }
        return Results.Created($"/api/v1/cms/glossary/{g.Id}", GlossaryView(g));
    }

    private static async Task<IResult> UpdateGlossaryTerm(Guid id, GlossaryRequest req, ClaimsPrincipal user, ContentDb db, TimeProvider clock)
    {
        var g = await db.GlossaryTerms.FirstOrDefaultAsync(x => x.Id == id);
        if (g is null) return Results.NotFound();
        if (ApplyGlossary(g, req) is { } bad) return bad;
        if (req.Active is { } active) g.Active = active;
        if (await db.GlossaryTerms.AnyAsync(x => x.MkTermKey == g.MkTermKey && x.Id != id)) return DuplicateTerm();
        g.UpdatedBy = ActorOf(user).Id; g.UpdatedAt = clock.GetUtcNow();
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex)) { return DuplicateTerm(); }
        return Results.Ok(GlossaryView(g));
    }

    private static async Task<IResult> DeactivateGlossaryTerm(Guid id, ClaimsPrincipal user, ContentDb db, TimeProvider clock)
    {
        var g = await db.GlossaryTerms.FirstOrDefaultAsync(x => x.Id == id);
        if (g is null) return Results.NotFound();
        if (g.Active)
        {
            g.Active = false; g.UpdatedBy = ActorOf(user).Id; g.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync();
        }
        return Results.Ok(GlossaryView(g));
    }

    // ---- sources
    private static async Task<IResult> AddSource(Guid id, SourceRequest req, ClaimsPrincipal user, ContentDb db, TranslationWorkflow wf)
    {
        if (string.IsNullOrWhiteSpace(req.Citation) || req.Citation.Length > 500) return Problems.Validation("citation", "Citation is required (max 500 characters).");
        if (req.Url is { Length: > 0 } url && (url.Length > 500 || !Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")))
            return Problems.Validation("url", "URL must be an absolute http(s) address.");
        if (!await db.Questions.AnyAsync(q => q.Id == id)) return Results.NotFound();
        var s = new SourceReference { Id = Guid.NewGuid(), QuestionId = id, Citation = req.Citation.Trim(), Url = req.Url, DateChecked = req.DateChecked };
        db.SourceReferences.Add(s);
        await wf.ResetForChangeAsync(id, "sources_changed", ActorOf(user));
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Results.Problem("The question was changed by someone else. Reload and try again.", statusCode: StatusCodes.Status409Conflict); }
        return Results.Created($"/api/v1/cms/questions/{id}", new { s.Id });
    }

    private static async Task<IResult> RemoveSource(Guid id, Guid sourceId, ClaimsPrincipal user, ContentDb db, TranslationWorkflow wf)
    {
        var s = await db.SourceReferences.FirstOrDefaultAsync(x => x.Id == sourceId && x.QuestionId == id);
        if (s is null) return Results.NotFound();
        var remaining = await db.SourceReferences.CountAsync(x => x.QuestionId == id);
        var reviewed = await db.QuestionTranslations.AnyAsync(t => t.QuestionId == id && t.Status != TranslationStatus.MachineDraft);
        if (remaining == 1 && reviewed)
            return Results.Problem("The last source cannot be removed while checked or approved translations exist.", statusCode: StatusCodes.Status409Conflict);
        db.SourceReferences.Remove(s);
        await wf.ResetForChangeAsync(id, "sources_changed", ActorOf(user));
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Results.Problem("The question was changed by someone else. Reload and try again.", statusCode: StatusCodes.Status409Conflict); }
        return Results.NoContent();
    }

    // ---- releases
    private static async Task<IResult> Publish(string language, ClaimsPrincipal user, ReleasePublisher publisher, IOptions<ContentOptions> options)
    {
        if (!options.Value.Languages.Contains(language)) return Problems.Validation("language", "Unsupported language.");
        return Map(await publisher.PublishAsync(language, ActorOf(user)),
            r => new { r.Id, r.Language, r.Version, r.Checksum, r.CatalogChecksum, Signed = r.Signature != null, r.SignatureKeyId, r.CreatedAt, r.CreatedByName });
    }

    private static async Task<IResult> ListReleases(ContentDb db)
    {
        var rows = await db.ContentReleases.AsNoTracking().Select(r => new { r.Language, r.Version, r.Checksum, r.CatalogChecksum, Signed = r.Signature != null, r.SignatureKeyId, r.CreatedAt, r.CreatedByName }).ToListAsync();
        return Results.Ok(rows.OrderBy(r => r.Language).ThenBy(r => r.Version));
    }
}
