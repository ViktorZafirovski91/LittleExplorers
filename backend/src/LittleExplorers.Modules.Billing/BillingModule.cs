using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Billing.Endpoints;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LittleExplorers.Modules.Billing;

/// <summary>Public entry point of the Billing module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class BillingModule
{
    public const string Name = "Billing";

    /// <summary>Staff grant endpoints: Admin only (ADR-0009 section 4). Role names come from SharedKernel; Identity issues the claims.</summary>
    public const string AdminPolicy = "Billing.Admin";

    public static IServiceCollection AddBillingModule(this IServiceCollection services, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);

        services.TryAddSingleton(TimeProvider.System);
        services.AddAuthorizationBuilder().AddPolicy(AdminPolicy, p => p.RequireRole(StaffRoles.Admin));

        var connection = config.GetConnectionString("Billing") ?? config.GetConnectionString("Identity");
        if (!string.IsNullOrEmpty(connection))
        {
            services.AddDbContext<BillingDb>(o => o.UseNpgsql(connection));
            services.AddScoped<EntitlementChanges>();
            // Replace, not TryAdd: Billing wins whatever the registration order, so the stub is never kept by accident (ADR-0009 section 4).
            // Without a connection (no database) the stub from SharedKernel stays and its config flags keep working.
            services.Replace(ServiceDescriptor.Scoped<IEntitlementReader, EntitlementService>());
            services.Replace(ServiceDescriptor.Scoped<IProfileLimitProvider, PlanLimitProvider>());
        }
        return services;
    }

    public static IEndpointRouteBuilder MapBillingEndpoints(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        EntitlementEndpoints.Map(routes);
        GrantEndpoints.Map(routes);
        return routes;
    }
}
