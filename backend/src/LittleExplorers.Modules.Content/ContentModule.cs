using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Modules.Content;

/// <summary>Public entry point of the Content module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class ContentModule
{
    public const string Name = "Content";

    public static IServiceCollection AddContentModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapContentEndpoints(this IEndpointRouteBuilder routes) => routes;
}
