using System.Security.Claims;
using LittleExplorers.SharedKernel;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Domain;
using LittleExplorers.Modules.Identity.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Identity.Endpoints;

internal static class ProfileEndpoints
{
    private static readonly Dictionary<string, AgeBand> Bands = new()
    {
        ["5-7"] = AgeBand.Age5To7, ["8-10"] = AgeBand.Age8To10, ["11-12"] = AgeBand.Age11To12,
    };

    public static void Map(IEndpointRouteBuilder routes)
    {
        var g = routes.MapGroup("/profiles").RequireAuthorization().WithAccountBodyLimit();
        g.MapGet("/", List);
        g.MapPost("/", Create);
        g.MapPut("/{id:guid}", Update);
        g.MapDelete("/{id:guid}", Delete);
    }

    internal static string BandText(AgeBand b) => Bands.First(kv => kv.Value == b).Key;

    private static ProfileResponse ToResponse(ChildProfile p) =>
        new(p.Id, p.DisplayName, p.Avatar, BandText(p.AgeBand), p.AppLanguage, p.LearningLanguage);

    private static Dictionary<string, string[]>? Validate(ProfileRequest r, FamilyOptions opt)
    {
        var e = new Dictionary<string, string[]>();
        var name = r.DisplayName?.Trim() ?? string.Empty;
        if (name.Length is 0 or > Limits.DisplayNameMax) e["displayName"] = [$"Display name must be 1-{Limits.DisplayNameMax} characters."];
        if (r.Avatar is null || !opt.Avatars.Contains(r.Avatar)) e["avatar"] = ["Choose one of the available avatars."];
        if (r.AgeBand is null || !Bands.ContainsKey(r.AgeBand)) e["ageBand"] = ["Age band must be 5-7, 8-10 or 11-12."];
        if (r.AppLanguage is null || !opt.SupportedLanguages.Contains(r.AppLanguage)) e["appLanguage"] = ["Unsupported language."];
        if (r.LearningLanguage is null || !opt.SupportedLanguages.Contains(r.LearningLanguage)) e["learningLanguage"] = ["Unsupported language."];
        return e.Count == 0 ? null : e;
    }

    private static async Task<IResult> List(ClaimsPrincipal principal, IdentityDb db)
    {
        var id = FamilyEndpoints.FamilyId(principal);
        // A family has a handful of profiles, so ordering in memory is fine (and provider-independent).
        var items = await db.ChildProfiles.AsNoTracking().Where(p => p.FamilyId == id).ToListAsync();
        return Results.Ok(items.OrderBy(p => p.CreatedAt).Select(ToResponse));
    }

    private static async Task<IResult> Create(
        ProfileRequest req, ClaimsPrincipal principal, IdentityDb db, IProfileLimitProvider limits,
        IOptions<FamilyOptions> options, TimeProvider clock)
    {
        if (Validate(req, options.Value) is { } errors) return Results.ValidationProblem(errors);
        var familyId = FamilyEndpoints.FamilyId(principal);
        var limit = await limits.GetLimitAsync(familyId);
        // Read the family row (and its concurrency stamp) BEFORE counting. The save below rewrites the stamp, so a concurrent create
        // that counted too early fails its UPDATE instead of exceeding the limit. Same on PostgreSQL and SQLite, no table lock.
        var family = await db.Users.FirstOrDefaultAsync(u => u.Id == familyId);
        if (family is null) return Results.NotFound();
        if (await db.ChildProfiles.CountAsync(p => p.FamilyId == familyId) >= limit)
            return Results.Problem($"Your plan allows up to {limit} child profile(s).", statusCode: StatusCodes.Status409Conflict);

        var p = new ChildProfile
        {
            Id = Guid.NewGuid(), FamilyId = familyId, DisplayName = req.DisplayName.Trim(), Avatar = req.Avatar,
            AgeBand = Bands[req.AgeBand], AppLanguage = req.AppLanguage, LearningLanguage = req.LearningLanguage,
            CreatedAt = clock.GetUtcNow(),
        };
        db.ChildProfiles.Add(p);
        family.ConcurrencyStamp = Guid.NewGuid().ToString();
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Problem("Your profiles were changed at the same time. Please try again.", statusCode: StatusCodes.Status409Conflict);
        }
        return Results.Created($"/api/v1/profiles/{p.Id}", ToResponse(p));
    }

    private static async Task<IResult> Update(
        Guid id, ProfileRequest req, ClaimsPrincipal principal, IdentityDb db, IOptions<FamilyOptions> options)
    {
        if (Validate(req, options.Value) is { } errors) return Results.ValidationProblem(errors);
        var familyId = FamilyEndpoints.FamilyId(principal);
        var p = await db.ChildProfiles.FirstOrDefaultAsync(x => x.Id == id && x.FamilyId == familyId);
        if (p is null) return Results.NotFound(); // other families' profiles look identical to missing ones
        p.DisplayName = req.DisplayName.Trim();
        p.Avatar = req.Avatar;
        p.AgeBand = Bands[req.AgeBand];
        p.AppLanguage = req.AppLanguage;
        p.LearningLanguage = req.LearningLanguage;
        await db.SaveChangesAsync();
        return Results.Ok(ToResponse(p));
    }

    private static async Task<IResult> Delete(
        Guid id, ClaimsPrincipal principal, IdentityDb db, [FromServices] IEnumerable<IProfileDataEraser> erasers)
    {
        var familyId = FamilyEndpoints.FamilyId(principal);
        var p = await db.ChildProfiles.FirstOrDefaultAsync(x => x.Id == id && x.FamilyId == familyId);
        if (p is null) return Results.NotFound();
        // Child data held by other modules (progress, favourites) is removed with the profile (F01-R6, F04-R10).
        foreach (var eraser in erasers) await eraser.EraseAsync([id]);
        db.ChildProfiles.Remove(p);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }
}
