using System.Text.Json.Serialization;

namespace LittleExplorers.Modules.Identity.Endpoints;

// Unknown JSON members are rejected, so a client cannot smuggle in e.g. realName or dateOfBirth (F01-R4).
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RegisterRequest(string Email, string Password, bool AcceptTerms, string PolicyVersion);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConfirmEmailRequest(Guid UserId, string Code);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record LoginRequest(string Email, string Password);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RefreshRequest(string RefreshToken);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ForgotPasswordRequest(string Email);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ResetPasswordRequest(string Email, string Code, string NewPassword);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PinRequest(string Pin);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AccountStatusResponse(bool EmailConfirmed, bool DeletionPending, DateTime? DeletionScheduledFor, bool PinSet);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SetPinRequest(string Pin, string? CurrentPin, string? CurrentPassword);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeleteAccountRequest(string Password);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProfileRequest(string DisplayName, string Avatar, string AgeBand, string AppLanguage, string LearningLanguage);

public sealed record ProfileResponse(Guid Id, string DisplayName, string Avatar, string AgeBand, string AppLanguage, string LearningLanguage);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateStaffRequest(string Email, string Password, string[]? Roles);
