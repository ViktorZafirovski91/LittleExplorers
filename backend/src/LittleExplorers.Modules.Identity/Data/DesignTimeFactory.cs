using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LittleExplorers.Modules.Identity.Data;

/// <summary>Used only by `dotnet ef`. Reads ConnectionStrings__Identity if set (for `database update`), else a placeholder.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<IdentityDb>
{
    public IdentityDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<IdentityDb>()
            .UseNpgsql(Environment.GetEnvironmentVariable("ConnectionStrings__Identity") ?? "Host=localhost;Database=design_time")
            .Options);
}
