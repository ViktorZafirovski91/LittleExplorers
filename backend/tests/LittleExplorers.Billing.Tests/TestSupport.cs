using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.SharedKernel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Billing.Tests;

/// <summary>A clock the test moves by hand.</summary>
public sealed class FakeTime(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
    public void Set(DateTimeOffset value) => _now = value;
}

/// <summary>An in-memory SQLite BillingDb; every <see cref="NewContext"/> is an independent context on the same database.</summary>
internal sealed class TestDb : IDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    public FakeTime Time { get; } = new(Start);

    public TestDb()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();
    }

    public BillingDb NewContext() => new(new DbContextOptionsBuilder<BillingDb>().UseSqlite(_connection).Options);

    public EntitlementChanges Changes(BillingDb db) => new(db, Time);

    public EntitlementService Reader(BillingDb db) => new(db, Time);

    public void Dispose() => _connection.Dispose();
}
