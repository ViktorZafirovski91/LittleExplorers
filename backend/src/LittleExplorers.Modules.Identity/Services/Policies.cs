using LittleExplorers.SharedKernel;

namespace LittleExplorers.Modules.Identity.Services;

public sealed class FamilyOptions
{
    public int DefaultProfileLimit { get; set; } = 1;
    public int DeletionGraceDays { get; set; } = 30;
    public int PinMaxAttempts { get; set; } = 5;
    public int PinLockMinutes { get; set; } = 15;
    public string[] SupportedLanguages { get; set; } = ["mk", "en"];
    public string[] Avatars { get; set; } = ["fox", "owl", "bear", "cat", "dog", "panda", "lion", "frog"];
}

/// <summary>Fallback for hosts without Billing; Billing replaces it with plan-based limits (ADR-0009 section 4).</summary>
public sealed class ConfiguredProfileLimitProvider(Microsoft.Extensions.Options.IOptions<FamilyOptions> options)
    : IProfileLimitProvider
{
    public Task<int> GetLimitAsync(Guid familyId, CancellationToken ct = default) =>
        Task.FromResult(options.Value.DefaultProfileLimit);
}
