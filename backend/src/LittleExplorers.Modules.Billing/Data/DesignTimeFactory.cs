using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LittleExplorers.Modules.Billing.Data;

/// <summary>Used only by `dotnet ef`. Reads ConnectionStrings__Billing if set, else a placeholder.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<BillingDb>
{
    public BillingDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<BillingDb>()
            .UseNpgsql(Environment.GetEnvironmentVariable("ConnectionStrings__Billing") ?? "Host=localhost;Database=design_time")
            .Options);
}
