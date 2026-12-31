using LittleExplorers.Modules.Identity.Domain;
using Microsoft.AspNetCore.Identity;

namespace LittleExplorers.Modules.Identity.Services;

/// <summary>
/// Spends the cost of one password-hash verification where the real work was skipped (unknown, unconfirmed or locked
/// account; register of an existing email), so response time does not reveal whether an account exists (QA D4).
/// </summary>
public interface IPasswordTimingEqualizer
{
    void Spend(string? password);
}

/// <summary>Uses a private default hasher (same algorithm and cost as Identity's), so it can be a singleton while the registered hasher is scoped.</summary>
internal sealed class DummyHashTimingEqualizer : IPasswordTimingEqualizer
{
    private readonly PasswordHasher<FamilyAccount> _hasher = new();
    private readonly FamilyAccount _user = new();
    private readonly string _hash;

    public DummyHashTimingEqualizer() => _hash = _hasher.HashPassword(_user, Guid.NewGuid().ToString("N"));

    public void Spend(string? password) => _hasher.VerifyHashedPassword(_user, _hash, password ?? string.Empty);
}
