namespace LittleExplorers.Modules.Identity.Services;

/// <summary>Plan limit on child profiles. F06 (subscriptions) will provide the real implementation.</summary>
public interface IProfileLimitProvider
{
    Task<int> GetLimitAsync(Guid familyId, CancellationToken ct = default);
}

public sealed class FamilyOptions
{
    public int DefaultProfileLimit { get; set; } = 1;
    public int DeletionGraceDays { get; set; } = 30;
    public int PinMaxAttempts { get; set; } = 5;
    public int PinLockMinutes { get; set; } = 15;
    public string[] SupportedLanguages { get; set; } = ["mk", "en"];
    public string[] Avatars { get; set; } = ["fox", "owl", "bear", "cat", "dog", "panda", "lion", "frog"];
}

public sealed class ConfiguredProfileLimitProvider(Microsoft.Extensions.Options.IOptions<FamilyOptions> options)
    : IProfileLimitProvider
{
    public Task<int> GetLimitAsync(Guid familyId, CancellationToken ct = default) =>
        Task.FromResult(options.Value.DefaultProfileLimit);
}
