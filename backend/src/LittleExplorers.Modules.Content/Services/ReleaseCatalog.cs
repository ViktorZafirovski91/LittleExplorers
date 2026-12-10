using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>
/// The public "catalog" view of a release (ADR-0007 section 2, F04-R9, acceptance 5). Free questions stay complete; every other
/// question is cut down to a fixed allow-list, so a field added to the release later is private until someone decides otherwise.
/// </summary>
public static class ReleaseCatalog
{
    /// <summary>What a locked question may show anonymously: no short answer, levels, objective, sources or quiz.</summary>
    private static readonly string[] LockedFields = ["id", "categoryId", "tags", "ageBands", "isFree", "title"];

    /// <summary>Builds the catalog JSON from a full release payload. Only a question that says <c>isFree: true</c> keeps its text.</summary>
    public static string Build(string payloadJson)
    {
        var root = JsonNode.Parse(payloadJson)?.AsObject() ?? throw new InvalidOperationException("Release payload is not a JSON object.");
        if (root["questions"] is JsonArray questions)
        {
            foreach (var node in questions)
            {
                var question = node?.AsObject() ?? throw new InvalidOperationException("Release question is not a JSON object.");
                if (question["isFree"] is JsonValue free && free.TryGetValue<bool>(out var isFree) && isFree) continue;
                foreach (var key in question.Select(p => p.Key).Where(k => !LockedFields.Contains(k)).ToList())
                    question.Remove(key);
                question["isFree"] = false;
            }
        }
        return root.ToJsonString(TranslationWorkflow.Json);
    }

    public static string ChecksumOf(string json) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();

    /// <summary>
    /// Releases published before the split have no catalog yet. Compute it from the stored payload, sign it, and store it once;
    /// the full payload is never touched. A concurrent first read that loses the race adopts the winner's stored values.
    /// </summary>
    public static async Task EnsureAsync(ContentDb db, ReleaseSigner signer, ContentRelease release, CancellationToken ct = default)
    {
        if (release.CatalogJson is not null && release.CatalogChecksum is not null) return;
        var json = Build(release.PayloadJson);
        var checksum = ChecksumOf(json);
        var signed = signer.Sign(json);
        var signature = signed?.Signature;
        var keyId = signed?.KeyId;
        var updated = await db.ContentReleases.Where(r => r.Id == release.Id && (r.CatalogJson == null || r.CatalogChecksum == null))
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.CatalogJson, json)
                .SetProperty(r => r.CatalogChecksum, checksum)
                .SetProperty(r => r.CatalogSignature, signature)
                .SetProperty(r => r.CatalogSignatureKeyId, keyId), ct);
        if (updated == 1)
        {
            release.CatalogJson = json; release.CatalogChecksum = checksum;
            release.CatalogSignature = signature; release.CatalogSignatureKeyId = keyId;
            return;
        }
        var stored = await db.ContentReleases.AsNoTracking().Where(r => r.Id == release.Id)
            .Select(r => new { r.CatalogJson, r.CatalogChecksum, r.CatalogSignature, r.CatalogSignatureKeyId }).SingleAsync(ct);
        release.CatalogJson = stored.CatalogJson; release.CatalogChecksum = stored.CatalogChecksum;
        release.CatalogSignature = stored.CatalogSignature; release.CatalogSignatureKeyId = stored.CatalogSignatureKeyId;
    }
}
