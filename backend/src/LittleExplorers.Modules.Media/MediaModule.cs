using LittleExplorers.Modules.Media.Data;
using LittleExplorers.Modules.Media.Endpoints;
using LittleExplorers.Modules.Media.Services;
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

namespace LittleExplorers.Modules.Media;

/// <summary>Public entry point of the Media module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class MediaModule
{
    public const string Name = "Media";

    internal const string ReadPolicy = "media.read";
    internal const string WritePolicy = "media.write";
    internal const string FetchRateLimitPolicy = "media-fetch";

    public static IServiceCollection AddMediaModule(this IServiceCollection services, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);

        services.Configure<MediaOptions>(config.GetSection("Media"));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IMediaStorage, LocalDiskMediaStorage>();

        // Per-IP limit on the image bytes endpoint, in memory only (nothing stored about the child or profile). The number of
        // tracked addresses is bounded: later addresses share one overflow partition.
        var fetchLimit = Math.Max(1, config.GetValue<int?>("Media:FetchRequestsPerMinute") ?? new MediaOptions().FetchRequestsPerMinute);
        var partitions = new RateLimitPartitionKeys();
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(FetchRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                partitions.Resolve(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = fetchLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });

        // Authorisation by role name only; the Identity module issues the role claims (same roles as content authoring).
        services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, p => p.RequireRole(StaffRoles.All))
            .AddPolicy(WritePolicy, p => p.RequireRole(StaffRoles.Author, StaffRoles.Reviewer, StaffRoles.Admin));

        var connection = config.GetConnectionString("Media") ?? config.GetConnectionString("Identity");
        if (!string.IsNullOrEmpty(connection))
        {
            services.AddDbContext<MediaDb>(o => o.UseNpgsql(connection));
            services.AddScoped<MediaUploads>();
            services.AddScoped<RightsReview>();
            services.AddScoped<IMediaAssetCatalog, MediaAssetCatalog>();
        }
        return services;
    }

    public static IEndpointRouteBuilder MapMediaEndpoints(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        // The services exist only with a Media/Identity connection string; without it the endpoints would fail on every request.
        var registered = routes.ServiceProvider.GetService<IServiceProviderIsService>();
        if (registered is not null && !registered.IsService(typeof(MediaUploads)))
            throw new InvalidOperationException(
                "The Media endpoints need a database: set ConnectionStrings:Media (or ConnectionStrings:Identity) before starting the API.");
        MediaEndpoints.Map(routes);
        return routes;
    }
}
