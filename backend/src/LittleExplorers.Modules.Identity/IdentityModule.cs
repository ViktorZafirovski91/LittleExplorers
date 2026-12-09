using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Modules.Identity;

/// <summary>Public entry point of the Identity module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class IdentityModule
{
    public const string Name = "Identity";

    public static IServiceCollection AddIdentityModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder routes) => routes;
}
