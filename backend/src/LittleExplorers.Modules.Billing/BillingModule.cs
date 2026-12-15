using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Billing.Endpoints;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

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
        else
        {
            // One clear line at startup instead of obscure failures later: grants and plan limits are unavailable in this host.
            services.AddHostedService<NoDatabaseWarning>();
        }
        return services;
    }

    /// <summary>Logs once at startup that Billing runs without a database (stub entitlements, configured profile limit). Logs no data.</summary>
    internal sealed class NoDatabaseWarning(ILogger<NoDatabaseWarning> logger) : IHostedService
    {
        private static readonly Action<ILogger, Exception?> NoDatabase = LoggerMessage.Define(LogLevel.Warning, new EventId(1, nameof(NoDatabase)),
            "Billing has no database connection (ConnectionStrings:Billing or :Identity). Using the stub entitlement reader and the configured profile limit; the billing endpoints are not mapped.");

        public Task StartAsync(CancellationToken cancellationToken)
        {
            NoDatabase(logger, null);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    public static IEndpointRouteBuilder MapBillingEndpoints(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        // Without a database the endpoints could only fail with a 500 on first use; leave them out (the startup warning says why).
        if (routes.ServiceProvider.GetService<IServiceProviderIsService>()?.IsService(typeof(EntitlementChanges)) == false) return routes;
        EntitlementEndpoints.Map(routes);
        GrantEndpoints.Map(routes);
        return routes;
    }
}
