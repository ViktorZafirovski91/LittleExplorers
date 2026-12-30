using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>Builds immutable per-language releases from approved content only (F02-R7).</summary>
public sealed class ReleasePublisher(ContentDb db, TimeProvider clock, ReleaseSigner signer, IMediaAssetCatalog media, IOptions<ContentOptions> options)
{
    private sealed record ImageRef(MediaAssetInfo Asset, string Alt);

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
        var orderedCategories = categories.OrderBy(c => c.SortOrder).ThenBy(c => c.Slug).ToList();
        var (questionImages, categoryImages, imageError) = await ResolveImagesAsync(questions, translations, orderedCategories, names, ct);
        if (imageError is not null) return Outcome.Fail<ContentRelease>(Failure.Conflict, imageError);

        var last = await db.ContentReleases.Where(r => r.Language == language).MaxAsync(r => (int?)r.Version, ct) ?? 0;
        var version = last + 1;

        var payload = new
        {
            language,
            version,
            createdAt = now,
            categories = orderedCategories.Select(c => new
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
                    quiz = (JsonSerializer.Deserialize<QuizItem[]>(t.QuizJson, TranslationWorkflow.Json)!).Select(x => x with { Layer = x.Layer is < 1 or > 3 ? 1 : x.Layer }),
                };
            }),
        };
        var json = JsonSerializer.Serialize(payload, TranslationWorkflow.Json);
        // The optional image of each question and category (ADR-0012). Added only when present, so a release without images is
        // byte-identical to what was published before images existed and "nothing changed" detection keeps working.
        if (questionImages.Count + categoryImages.Count > 0)
        {
            var root = JsonNode.Parse(json)!.AsObject();
            AttachImages(root["questions"]!.AsArray(), questions.Select(q => q.Id).ToList(), questionImages);
            AttachImages(root["categories"]!.AsArray(), orderedCategories.Select(c => c.Id).ToList(), categoryImages);
            json = root.ToJsonString(TranslationWorkflow.Json);
        }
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

    private static void AttachImages(JsonArray items, IReadOnlyList<Guid> ids, IReadOnlyDictionary<Guid, ImageRef> images)
    {
        for (var i = 0; i < ids.Count; i++)
        {
            if (!images.TryGetValue(ids[i], out var image)) continue;
            // Bytes are never in the release; the hash names the file and is covered by the signature.
            items[i]!.AsObject()["image"] = new JsonObject
            {
                ["id"] = image.Asset.Id.ToString(), ["hash"] = image.Asset.Hash, ["w"] = image.Asset.Width, ["h"] = image.Asset.Height, ["alt"] = image.Alt,
            };
        }
    }

    /// <summary>
    /// Looks up and checks the images used by what is being published (ADR-0012): the asset exists, is active and not expired, is not
    /// placeholder art unless <see cref="ImageOptions.AllowPlaceholders"/>, and has alt text in this language. With
    /// <see cref="ImageOptions.RequireImage"/> (default off) every question and category needs one. Returns the first problem as a message.
    /// </summary>
    private async Task<(Dictionary<Guid, ImageRef> Questions, Dictionary<Guid, ImageRef> Categories, string? Error)> ResolveImagesAsync(
        List<Question> questions, Dictionary<Guid, QuestionTranslation> translations, List<Category> categories, List<CategoryTranslation> names, CancellationToken ct)
    {
        var forQuestions = new Dictionary<Guid, ImageRef>();
        var forCategories = new Dictionary<Guid, ImageRef>();
        var wanted = questions.Where(q => q.HeroMediaId is not null).Select(q => q.HeroMediaId!.Value)
            .Concat(categories.Where(c => c.CoverMediaId is not null).Select(c => c.CoverMediaId!.Value)).Distinct().ToList();
        var assets = await media.GetAsync(wanted, ct);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var switches = options.Value.Images;

        string? Problem(Guid? mediaId, string what, string? alt, Dictionary<Guid, ImageRef> into, Guid ownerId)
        {
            if (mediaId is not { } id) return switches.RequireImage ? $"{what} has no image, and images are required to publish." : null;
            if (!assets.TryGetValue(id, out var asset)) return $"The image of {what} no longer exists.";
            if (!asset.IsActive) return $"The image of {what} was withdrawn.";
            if (asset.ExpiresOn is { } expires && expires < today) return $"The image licence of {what} has expired.";
            if (asset.IsNotForProduction && !switches.AllowPlaceholders)
                return $"The image of {what} is placeholder or AI-assisted art, which cannot be published (Content:Images:AllowPlaceholders is off).";
            if (string.IsNullOrWhiteSpace(alt)) return $"The image of {what} needs alt text in this language.";
            into[ownerId] = new ImageRef(asset, alt);
            return null;
        }

        foreach (var q in questions)
            if (Problem(q.HeroMediaId, $"question {q.Id}", translations[q.Id].ImageAlt, forQuestions, q.Id) is { } error) return (new(), new(), error);
        foreach (var c in categories)
            if (Problem(c.CoverMediaId, $"category '{c.Slug}'", names.FirstOrDefault(n => n.CategoryId == c.Id)?.ImageAlt, forCategories, c.Id) is { } error) return (new(), new(), error);
        return (forQuestions, forCategories, null);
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
