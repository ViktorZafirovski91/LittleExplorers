using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LittleExplorers.Modules.Content.Data;

/// <summary>Used only by `dotnet ef`. Reads ConnectionStrings__Content if set, else a placeholder.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<ContentDb>
{
    public ContentDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ContentDb>()
            .UseNpgsql(Environment.GetEnvironmentVariable("ConnectionStrings__Content") ?? "Host=localhost;Database=design_time")
            .Options);
}
