using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Modules.Media;

/// <summary>Public entry point of the Media module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class MediaModule
{
    public const string Name = "Media";

    public static IServiceCollection AddMediaModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapMediaEndpoints(this IEndpointRouteBuilder routes) => routes;
}
