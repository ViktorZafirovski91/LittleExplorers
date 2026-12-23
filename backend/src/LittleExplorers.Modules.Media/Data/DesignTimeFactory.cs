using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LittleExplorers.Modules.Media.Data;

/// <summary>Used only by `dotnet ef`. Reads ConnectionStrings__Media if set, else a placeholder.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<MediaDb>
{
    public MediaDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MediaDb>()
            .UseNpgsql(Environment.GetEnvironmentVariable("ConnectionStrings__Media") ?? "Host=localhost;Database=design_time")
            .Options);
}
