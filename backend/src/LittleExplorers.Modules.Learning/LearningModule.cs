using LittleExplorers.Modules.Learning.Data;
using LittleExplorers.Modules.Learning.Endpoints;
using LittleExplorers.Modules.Learning.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LittleExplorers.Modules.Learning;

/// <summary>Public entry point of the Learning module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class LearningModule
{
    public const string Name = "Learning";

    public static IServiceCollection AddLearningModule(this IServiceCollection services, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);

        services.Configure<LearningOptions>(config.GetSection("Learning"));
        services.TryAddSingleton(TimeProvider.System);

        var connection = config.GetConnectionString("Learning") ?? config.GetConnectionString("Identity");
        if (!string.IsNullOrEmpty(connection))
        {
            services.AddDbContext<LearningDb>(o => o.UseNpgsql(connection));
            services.AddScoped<ProgressRecorder>();
            services.AddScoped<EventRetentionPurger>();
            services.AddScoped<IProfileDataEraser, LearningDataEraser>();
            services.AddHostedService<EventRetentionService>();
        }
        return services;
    }

    public static IEndpointRouteBuilder MapLearningEndpoints(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        LearningEndpoints.Map(routes);
        return routes;
    }
}
