using System.Collections.Concurrent;

namespace LittleExplorers.SharedKernel;

/// <summary>
/// Bounds the number of per-client rate-limiter partitions held in memory. The first <c>max</c> distinct keys (client
/// addresses) get their own partition; later ones share one overflow partition, so a flood of spoofed or IPv6
/// addresses cannot grow memory without bound.
/// </summary>
public sealed class RateLimitPartitionKeys(int max = RateLimitPartitionKeys.DefaultMax)
{
    public const int DefaultMax = 50_000;
    public const string Overflow = "overflow";
    private readonly ConcurrentDictionary<string, byte> _known = new();

    public string Resolve(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_known.ContainsKey(key)) return key;
        if (_known.Count >= max) return Overflow;
        _known.TryAdd(key, 0);
        return key;
    }
}
