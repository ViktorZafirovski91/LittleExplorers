using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Endpoints;
using LittleExplorers.Modules.Content.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LittleExplorers.Modules.Content;

/// <summary>Public entry point of the Content module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class ContentModule
{
    public const string Name = "Content";

    internal const string ReadPolicy = "content.read";
    internal const string WritePolicy = "content.write";
    internal const string ReviewPolicy = "content.review";
    internal const string PublishPolicy = "content.publish";

    public static IServiceCollection AddContentModule(this IServiceCollection services, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);

        services.Configure<ContentOptions>(config.GetSection("Content"));
        services.TryAddSingleton(TimeProvider.System);

        var connection = config.GetConnectionString("Content") ?? config.GetConnectionString("Identity");
        if (!string.IsNullOrEmpty(connection))
            services.AddDbContext<ContentDb>(o => o.UseNpgsql(connection));

        // Authorisation by role name only; the Identity module issues the role claims.
        services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, p => p.RequireRole(StaffRoles.All))
            .AddPolicy(WritePolicy, p => p.RequireRole(StaffRoles.Author, StaffRoles.Reviewer, StaffRoles.Admin))
            .AddPolicy(ReviewPolicy, p => p.RequireRole(StaffRoles.Reviewer, StaffRoles.Admin))
            .AddPolicy(PublishPolicy, p => p.RequireRole(StaffRoles.Publisher, StaffRoles.Admin));

        services.AddScoped<TranslationWorkflow>();
        services.AddScoped<ReleasePublisher>();
        return services;
    }

    public static IEndpointRouteBuilder MapContentEndpoints(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        CmsEndpoints.Map(routes);
        PublicEndpoints.Map(routes);
        return routes;
    }
}
