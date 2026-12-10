using System.Text.Json;
using LittleExplorers.Modules.Content.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Content.Endpoints;

/// <summary>Public "report an error" intake and the staff triage inbox (F02-R8, ADR-0005).</summary>
internal static class ReportEndpoints
{
    internal const int MaxBodyBytes = 1024;

    public static void Map(IEndpointRouteBuilder routes)
    {
        routes.MapPost("/content/questions/{id:guid}/reports", Submit).RequireRateLimiting(ContentModule.ReportRateLimitPolicy);

        var read = routes.MapGroup("/cms/reports").RequireAuthorization(ContentModule.ReadPolicy);
        var write = routes.MapGroup("/cms/reports").RequireAuthorization(ContentModule.WritePolicy);
        read.MapGet("/", List);
        read.MapGet("/{id:guid}", Get);
        write.MapPost("/{id:guid}/triage", (Guid id, ReportActionRequest? req, System.Security.Claims.ClaimsPrincipal user, ReportService svc) =>
            Act(svc.TriageAsync(id, req?.Note, CmsEndpoints.ActorOf(user))));
        write.MapPost("/{id:guid}/resolve", (Guid id, ReportActionRequest? req, System.Security.Claims.ClaimsPrincipal user, ReportService svc) =>
            Act(svc.ResolveAsync(id, req?.Note, CmsEndpoints.ActorOf(user))));
        write.MapPost("/{id:guid}/reject", (Guid id, ReportActionRequest? req, System.Security.Claims.ClaimsPrincipal user, ReportService svc) =>
            Act(svc.RejectAsync(id, req?.Note, CmsEndpoints.ActorOf(user))));
    }

    private static async Task<IResult> Submit(Guid id, HttpContext http, ReportService svc, IOptions<ReportOptions> options)
    {
        // A valid bearer token (any signed-in account) makes the request "signed in"; a bad token is just anonymous.
        var signedIn = http.User.Identity?.IsAuthenticated == true;
        if (options.Value.RequireSignedIn && !signedIn) return Results.Unauthorized();

        // The body is read by hand so the 1 KB cap holds with or without a Content-Length header.
        var buffer = new byte[MaxBodyBytes + 1];
        var total = 0;
        while (total < buffer.Length)
        {
            var n = await http.Request.Body.ReadAsync(buffer.AsMemory(total), http.RequestAborted);
            if (n == 0) break;
            total += n;
        }
        if (total > MaxBodyBytes) return Results.Problem("The report is too large.", statusCode: StatusCodes.Status413PayloadTooLarge);

        ReportRequest? req;
        try { req = JsonSerializer.Deserialize<ReportRequest>(buffer.AsSpan(0, total), TranslationWorkflow.Json); }
        catch (JsonException) { return Problems.Validation("body", "The request body is not valid."); }
        if (req is null) return Problems.Validation("body", "The request body is required.");

        var outcome = await svc.SubmitAsync(id, req.ReasonCode, req.Locale, req.Revision, req.Note, signedIn, http.RequestAborted);
        return outcome.Failure switch
        {
            Failure.None => Results.Accepted(),
            // Identical for unknown or archived question and for a missing translation: no probing.
            Failure.NotFound => Results.NotFound(),
            _ => Problems.Validation("report", outcome.Error ?? "Invalid report."),
        };
    }

    private static async Task<IResult> List(string? status, string? locale, string? reason, ReportService svc)
    {
        var o = await svc.ListAsync(status, locale, reason);
        return o.Ok ? Results.Ok(o.Value!.Select(r => new
        {
            r.Id, r.QuestionId, r.Locale, r.ReasonCode, r.Note, r.ReportCount, r.Status, r.RevisionAtReport,
            r.ResolutionRevision, r.CreatedAt, r.LastReportedAt,
        })) : Problems.Validation("filter", o.Error!);
    }

    private static async Task<IResult> Get(Guid id, ReportService svc)
    {
        var o = await svc.GetAsync(id);
        if (!o.Ok) return Results.NotFound();
        var (r, events, translation) = o.Value!;
        return Results.Ok(new
        {
            r.Id, r.QuestionId, r.Locale, r.TranslationId, r.RevisionAtReport, r.ReasonCode, r.Note, r.ReportCount, r.Status,
            r.CreatedAt, r.LastReportedAt, r.TriagedBy, r.TriagedAt, r.ResolvedBy, r.ResolvedByName, r.ResolvedAt,
            r.ResolutionNote, r.ResolutionRevision, Events = events, Translation = translation,
        });
    }

    private static async Task<IResult> Act(Task<Outcome<bool>> action)
    {
        var o = await action;
        return o.Failure switch
        {
            Failure.None => Results.NoContent(),
            Failure.NotFound => Results.NotFound(),
            Failure.Forbidden => Results.Problem(o.Error, statusCode: StatusCodes.Status403Forbidden),
            Failure.Conflict => Results.Problem(o.Error, statusCode: StatusCodes.Status409Conflict),
            _ => Results.Problem(o.Error, statusCode: StatusCodes.Status400BadRequest),
        };
    }
}
