using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Modules.Billing;

/// <summary>Public entry point of the Billing module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class BillingModule
{
    public const string Name = "Billing";

    public static IServiceCollection AddBillingModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapBillingEndpoints(this IEndpointRouteBuilder routes) => routes;
}
