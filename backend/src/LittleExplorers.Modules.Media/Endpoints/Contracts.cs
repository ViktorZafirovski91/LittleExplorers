using System.Text.Json.Serialization;

namespace LittleExplorers.Modules.Media.Endpoints;

/// <summary>Upload as JSON (no multipart form, so no antiforgery machinery): the file is Base64 in <c>contentBase64</c>.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UploadRequest(
    string? ContentBase64, string? SourceType, string? Author, string? Licence, string? Territory, DateOnly? ExpiresOn, string? AgreementRef);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PlaceholderRequest(string? Seed, int? Width, int? Height);
