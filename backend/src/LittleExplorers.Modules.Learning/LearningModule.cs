using LittleExplorers.Modules.Learning.Data;
using LittleExplorers.Modules.Learning.Endpoints;
using LittleExplorers.Modules.Learning.Services;
using LittleExplorers.SharedKernel;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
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
    internal const string RateLimitPolicy = "learning";

    public static IServiceCollection AddLearningModule(this IServiceCollection services, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);

        services.Configure<LearningOptions>(config.GetSection("Learning"));
        services.TryAddSingleton(TimeProvider.System);

        // Per client address, in memory only. Authentication runs after the limiter, so the key is the address, not the family.
        var partitionKeys = new RateLimitPartitionKeys();
        var limit = Math.Max(1, config.GetValue<int?>("Learning:RequestsPerMinute") ?? new LearningOptions().RequestsPerMinute);
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(RateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                partitionKeys.Resolve(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });

        var connection = config.GetConnectionString("Learning") ?? config.GetConnectionString("Identity");
        if (!string.IsNullOrEmpty(connection))
        {
            services.AddDbContext<LearningDb>(o => o.UseNpgsql(connection));
            services.AddScoped<ProgressRecorder>();
            services.AddScoped<EventRetentionPurger>();
            services.AddScoped<IProfileDataEraser, LearningDataEraser>();
            services.AddScoped<IProfileDataExporter, LearningDataExporter>();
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
