using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LittleExplorers.Modules.Learning.Data;

/// <summary>Used only by `dotnet ef`. Reads ConnectionStrings__Learning if set, else a placeholder.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<LearningDb>
{
    public LearningDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<LearningDb>()
            .UseNpgsql(Environment.GetEnvironmentVariable("ConnectionStrings__Learning") ?? "Host=localhost;Database=design_time")
            .Options);
}
