using System.Threading.RateLimiting;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>Per-IP limiter with a per-minute and a per-day window, held in memory only (ADR-0005).</summary>
internal sealed class ReportRateLimiter(int perMinute, int perDay) : RateLimiter
{
    private readonly FixedWindowRateLimiter _minute = Create(perMinute, TimeSpan.FromMinutes(1));
    private readonly FixedWindowRateLimiter _day = Create(perDay, TimeSpan.FromDays(1));

    private static FixedWindowRateLimiter Create(int limit, TimeSpan window) =>
        new(new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = window, QueueLimit = 0, AutoReplenishment = true });

    public override TimeSpan? IdleDuration => _minute.IdleDuration is { } m && _day.IdleDuration is { } d ? (m < d ? m : d) : null;

    public override RateLimiterStatistics? GetStatistics() => _minute.GetStatistics();

    protected override RateLimitLease AttemptAcquireCore(int permitCount)
    {
        var minute = _minute.AttemptAcquire(permitCount);
        if (!minute.IsAcquired) return minute;
        var day = _day.AttemptAcquire(permitCount);
        if (!day.IsAcquired) { minute.Dispose(); return day; }
        day.Dispose();
        return minute;
    }

    protected override ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken cancellationToken) =>
        new(AttemptAcquireCore(permitCount));

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _minute.Dispose(); _day.Dispose(); }
        base.Dispose(disposing);
    }
}
