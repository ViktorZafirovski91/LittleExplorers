using System.Security.Claims;
using LittleExplorers.Modules.Learning.Data;
using LittleExplorers.Modules.Learning.Domain;
using LittleExplorers.Modules.Learning.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Learning.Endpoints;

/// <summary>
/// /api/v1/learning/profiles/{profileId}/...  Every call derives the family from the bearer token and checks the profile
/// through <see cref="IProfileDirectory"/>; another family's profile id answers 404, the same as a missing one (ADR-0007 section 4).
/// The query text of a search never reaches this API (search is client-side) and nothing here logs request bodies.
/// </summary>
internal static class LearningEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var g = routes.MapGroup("/learning/profiles/{profileId:guid}").RequireAuthorization().RequireRateLimiting(LearningModule.RateLimitPolicy);
        g.MapPost("/events", PostEvents);
        g.MapGet("/favorites", ListFavorites);
        g.MapPut("/favorites/{questionId:guid}", AddFavorite);
        g.MapDelete("/favorites/{questionId:guid}", RemoveFavorite);
        g.MapGet("/progress", GetProgress);
    }

    private static async Task<bool> OwnsProfileAsync(Guid profileId, ClaimsPrincipal principal, IProfileDirectory profiles, CancellationToken ct)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var familyId)) return false;
        return await profiles.FindAsync(familyId, profileId, ct) is not null;
    }

    private static async Task<IResult> PostEvents(
        Guid profileId, EventBatchRequest body, ClaimsPrincipal principal, IProfileDirectory profiles,
        [FromServices] ProgressRecorder recorder, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        if (!await OwnsProfileAsync(profileId, principal, profiles, ct)) return Results.NotFound();
        var receivedAt = clock.GetUtcNow().UtcDateTime;
        var (events, errors) = EventValidator.Validate(body.Events, receivedAt);
        if (errors is not null) return Results.ValidationProblem(errors);
        try
        {
            var (accepted, duplicates) = await recorder.RecordAsync(profileId, events!, receivedAt, ct);
            return Results.Ok(new EventBatchResponse(accepted, duplicates));
        }
        catch (IngestionConflictException)
        {
            // Nothing from this batch was stored; resending the same event ids is safe.
            http.Response.Headers.RetryAfter = "1";
            return Results.Problem("Another update of this profile is in progress. Send the same batch again.", statusCode: StatusCodes.Status409Conflict);
        }
    }

    private static async Task<IResult> ListFavorites(
        Guid profileId, ClaimsPrincipal principal, IProfileDirectory profiles, [FromServices] LearningDb db, CancellationToken ct)
    {
        if (!await OwnsProfileAsync(profileId, principal, profiles, ct)) return Results.NotFound();
        var rows = await db.Favorites.AsNoTracking().Where(f => f.ProfileId == profileId).ToListAsync(ct);
        return Results.Ok(new FavoritesResponse(
            [.. rows.OrderByDescending(f => f.AddedAt).Select(f => new FavoriteItem(f.QuestionId, f.AddedAt))]));
    }

    private static async Task<IResult> AddFavorite(
        Guid profileId, Guid questionId, ClaimsPrincipal principal, IProfileDirectory profiles, [FromServices] LearningDb db,
        IOptions<LearningOptions> options, TimeProvider clock, IQuestionAccessReader questions, IEntitlementReader entitlements, CancellationToken ct)
    {
        if (!await OwnsProfileAsync(profileId, principal, profiles, ct)) return Results.NotFound();
        if (questionId == Guid.Empty) return Problems.Validation("questionId", "questionId must be a GUID.");
        // A family without premium cannot favourite a locked question (same 403 as the full release; ADR-0007 notes, QA D3).
        if (await questions.IsPremiumOnlyAsync(questionId, ct)
            && !(Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var familyId) && await entitlements.HasPremiumAsync(familyId, ct)))
            return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Premium content needs an active subscription.");
        if (await db.Favorites.AnyAsync(f => f.ProfileId == profileId && f.QuestionId == questionId, ct)) return Results.NoContent();
        if (await db.Favorites.CountAsync(f => f.ProfileId == profileId, ct) >= options.Value.MaxFavoritesPerProfile)
            return Results.Problem("This profile has reached the favourites limit.", statusCode: StatusCodes.Status409Conflict);
        db.Favorites.Add(new Favorite { ProfileId = profileId, QuestionId = questionId, AddedAt = clock.GetUtcNow().UtcDateTime });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A parallel PUT of the same favourite won the race: the result is what the caller asked for.
            db.ChangeTracker.Clear();
            if (!await db.Favorites.AnyAsync(f => f.ProfileId == profileId && f.QuestionId == questionId, ct)) throw;
        }
        return Results.NoContent();
    }

    private static async Task<IResult> RemoveFavorite(
        Guid profileId, Guid questionId, ClaimsPrincipal principal, IProfileDirectory profiles, [FromServices] LearningDb db, CancellationToken ct)
    {
        if (!await OwnsProfileAsync(profileId, principal, profiles, ct)) return Results.NotFound();
        await db.Favorites.Where(f => f.ProfileId == profileId && f.QuestionId == questionId).ExecuteDeleteAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> GetProgress(
        Guid profileId, ClaimsPrincipal principal, IProfileDirectory profiles, [FromServices] LearningDb db, CancellationToken ct)
    {
        if (!await OwnsProfileAsync(profileId, principal, profiles, ct)) return Results.NotFound();
        var rows = await db.QuestionProgress.AsNoTracking().Where(p => p.ProfileId == profileId).ToListAsync(ct);
        var favorites = await db.Favorites.CountAsync(f => f.ProfileId == profileId, ct);
        var items = rows
            .OrderByDescending(p => p.LastOpenedAt ?? DateTime.MinValue).ThenBy(p => p.QuestionId)
            .Select(p => new QuestionProgressItem(
                p.QuestionId, p.CategoryId, p.FirstOpenedAt, p.LastOpenedAt, p.OpenCount, p.MeaningfullyViewedAt,
                p.QuizAttempts > 0 && p.QuizTotal is { } total
                    ? new QuizSummary(p.QuizAttempts, total, p.BestCorrect ?? 0, p.LatestCorrect ?? 0, p.LatestQuizAt)
                    : null))
            .ToArray();
        var totals = new ProgressTotals(
            QuestionsOpened: rows.Count(p => p.OpenCount > 0),
            QuestionsMeaningfullyViewed: rows.Count(p => p.MeaningfullyViewedAt is not null),
            QuizzesCompleted: rows.Count(p => p.QuizAttempts > 0),
            QuizAttempts: rows.Sum(p => p.QuizAttempts),
            Favorites: favorites);
        return Results.Ok(new ProgressResponse(totals, items));
    }
}
