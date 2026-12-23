using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>Builds immutable per-language releases from approved content only (F02-R7).</summary>
public sealed class ReleasePublisher(ContentDb db, TimeProvider clock, ReleaseSigner signer)
{
    public async Task<Outcome<ContentRelease>> PublishAsync(string language, Actor actor, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var approved = await db.QuestionTranslations.AsNoTracking()
            .Where(t => t.Locale == language && t.Status == TranslationStatus.Approved).ToListAsync(ct);
        var questionIds = approved.Select(t => t.QuestionId).ToList();
        var questions = (await db.Questions.AsNoTracking().Where(q => !q.Archived && questionIds.Contains(q.Id)).ToListAsync(ct))
            .OrderBy(q => q.CreatedAt).ThenBy(q => q.Id).ToList();
        if (questions.Count == 0)
            return Outcome.Fail<ContentRelease>(Failure.Conflict, "There is no approved content in this language to publish.");

        var sources = (await db.SourceReferences.AsNoTracking().Where(s => questionIds.Contains(s.QuestionId)).ToListAsync(ct))
            .GroupBy(s => s.QuestionId).ToDictionary(g => g.Key, g => g.OrderBy(s => s.DateChecked).ThenBy(s => s.Id).ToList());
        var categoryIds = questions.Select(q => q.CategoryId).Distinct().ToList();
        var categories = await db.Categories.AsNoTracking().Where(c => categoryIds.Contains(c.Id)).ToListAsync(ct);
        var names = await db.CategoryTranslations.AsNoTracking().Where(n => n.Locale == language && categoryIds.Contains(n.CategoryId)).ToListAsync(ct);
        var translations = approved.ToDictionary(t => t.QuestionId);

        var last = await db.ContentReleases.Where(r => r.Language == language).MaxAsync(r => (int?)r.Version, ct) ?? 0;
        var version = last + 1;

        var payload = new
        {
            language,
            version,
            createdAt = now,
            categories = categories.OrderBy(c => c.SortOrder).ThenBy(c => c.Slug).Select(c => new
            {
                id = c.Id, slug = c.Slug, name = names.FirstOrDefault(n => n.CategoryId == c.Id)?.Name ?? c.Slug,
            }),
            questions = questions.Select(q =>
            {
                var t = translations[q.Id];
                return new
                {
                    id = q.Id, categoryId = q.CategoryId,
                    tags = q.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries),
                    ageBands = q.AgeBands.Split(',', StringSplitOptions.RemoveEmptyEntries),
                    isFree = q.IsFree,
                    title = t.Title, shortAnswer = t.ShortAnswer,
                    levels = new { age5to7 = t.Level5To7, age8to10 = t.Level8To10, age11to12 = t.Level11To12 },
                    layers = new[]
                    {
                        new { band = "5-7", text = t.Level5To7 },
                        new { band = "8-10", text = t.Level8To10 },
                        new { band = "11-12", text = t.Level11To12 },
                    },
                    learningObjective = t.LearningObjective,
                    revision = t.Revision,
                    sources = sources.GetValueOrDefault(q.Id)?.Select(s => new { citation = s.Citation, url = s.Url, dateChecked = s.DateChecked }),
                    quiz = (JsonSerializer.Deserialize<QuizItem[]>(t.QuizJson, TranslationWorkflow.Json) ?? []).Select(x => x with { Layer = x.Layer is < 1 or > 3 ? 1 : x.Layer }),
                };
            }),
        };
        var json = JsonSerializer.Serialize(payload, TranslationWorkflow.Json);
        // Publishing with nothing new would only mint an identical version (D5): compare with the latest release, ignoring
        // the two fields that differ by construction.
        if (last > 0)
        {
            var previous = await db.ContentReleases.AsNoTracking().Where(r => r.Language == language && r.Version == last)
                .Select(r => r.PayloadJson).FirstOrDefaultAsync(ct);
            if (previous is not null && SameContent(previous, json))
                return Outcome.Fail<ContentRelease>(Failure.Conflict, $"Nothing has changed since version {last}; there is nothing new to publish.");
        }
        // The signature covers the exact stored bytes, so it also binds language and version (both are in the payload).
        var signature = signer.Sign(json);
        // The anonymous view is built and signed here, once, in the same transaction as the full payload (ADR-0007 section 2).
        var catalog = ReleaseCatalog.Build(json);
        var catalogSignature = signer.Sign(catalog);
        var release = new ContentRelease
        {
            Id = Guid.NewGuid(), Language = language, Version = version, PayloadJson = json,
            Checksum = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant(),
            Signature = signature?.Signature, SignatureKeyId = signature?.KeyId,
            CatalogJson = catalog, CatalogChecksum = ReleaseCatalog.ChecksumOf(catalog),
            CatalogSignature = catalogSignature?.Signature, CatalogSignatureKeyId = catalogSignature?.KeyId,
            CreatedBy = actor.Id, CreatedByName = actor.Name, CreatedAt = now,
        };
        db.ContentReleases.Add(release);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return Outcome.Fail<ContentRelease>(Failure.Conflict, "Another release was published at the same time. Try again.");
        }
        return Outcome.Success(release);
    }

    private static bool SameContent(string previousJson, string newJson)
    {
        static JsonNode? Strip(string json)
        {
            var node = JsonNode.Parse(json);
            if (node is JsonObject o) { o.Remove("version"); o.Remove("createdAt"); }
            return node;
        }
        return JsonNode.DeepEquals(Strip(previousJson), Strip(newJson));
    }
}
