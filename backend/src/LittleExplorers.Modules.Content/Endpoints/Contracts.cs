using System.Text.Json.Serialization;
using LittleExplorers.Modules.Content.Services;

namespace LittleExplorers.Modules.Content.Endpoints;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CategoryRequest(string Slug, int SortOrder);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CategoryNameRequest(string Name, string? ImageAlt = null);

/// <summary>Attaches (or, with null, removes) an image asset of the Media module.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MediaRefRequest(Guid? MediaId);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record QuestionRequest(Guid CategoryId, string[]? Tags, string[]? AgeBands, bool IsFree);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TranslationRequest(
    string Title, string ShortAnswer, string Level5To7, string Level8To10, string Level11To12,
    string LearningObjective, string Method, string? Engine, QuizItem[]? Quiz, string? ImageAlt = null, string? ImageCaption = null);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SourceRequest(string Citation, string? Url, DateOnly DateChecked);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReportRequest(string? ReasonCode, string? Locale, int? Revision, string? Note);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReportActionRequest(string? Note);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AcknowledgeRequest(string? Note);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GlossaryRequest(string MkTerm, string[]? EnAccepted, string? MatchMode, string? Note, bool? Active);
