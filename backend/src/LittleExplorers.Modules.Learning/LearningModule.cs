using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Modules.Learning;

/// <summary>Public entry point of the Learning module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class LearningModule
{
    public const string Name = "Learning";

    public static IServiceCollection AddLearningModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapLearningEndpoints(this IEndpointRouteBuilder routes) => routes;
}
