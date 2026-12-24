using LittleExplorers.Modules.Media.Data;
using LittleExplorers.Modules.Media.Endpoints;
using LittleExplorers.Modules.Media.Services;
using LittleExplorers.SharedKernel;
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

    public static IServiceCollection AddMediaModule(this IServiceCollection services, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);

        services.Configure<MediaOptions>(config.GetSection("Media"));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IMediaStorage, LocalDiskMediaStorage>();

        // Authorisation by role name only; the Identity module issues the role claims (same roles as content authoring).
        services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, p => p.RequireRole(StaffRoles.All))
            .AddPolicy(WritePolicy, p => p.RequireRole(StaffRoles.Author, StaffRoles.Reviewer, StaffRoles.Admin));

        var connection = config.GetConnectionString("Media") ?? config.GetConnectionString("Identity");
        if (!string.IsNullOrEmpty(connection))
        {
            services.AddDbContext<MediaDb>(o => o.UseNpgsql(connection));
            services.AddScoped<MediaUploads>();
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
