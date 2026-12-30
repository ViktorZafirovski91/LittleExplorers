using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Endpoints;
using LittleExplorers.Modules.Content.Services;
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

namespace LittleExplorers.Modules.Content;

/// <summary>Public entry point of the Content module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class ContentModule
{
    public const string Name = "Content";

    internal const string ReadPolicy = "content.read";
    internal const string WritePolicy = "content.write";
    internal const string ReviewPolicy = "content.review";
    internal const string PublishPolicy = "content.publish";

    internal const string ReportRateLimitPolicy = "content-report";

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

        services.Configure<ReportOptions>(config.GetSection("Content:Reports"));
        var reports = config.GetSection("Content:Reports").Get<ReportOptions>() ?? new ReportOptions();
        var partitionKeys = new RateLimitPartitionKeys();
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(ReportRateLimitPolicy, ctx => RateLimitPartition.Get(
                partitionKeys.Resolve(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                _ => new ReportRateLimiter(reports.PerMinute, reports.PerDay)));
        });

        services.AddScoped<TranslationChecks>();
        services.AddScoped<TranslationWorkflow>();
        services.AddScoped<ReportService>();
        services.AddScoped<ReportNotePurger>();
        if (!string.IsNullOrEmpty(connection)) services.AddHostedService<ReportNotePurgeService>();
        // Fails at startup (not at first publish) when the key is missing but required, or not a P-256 PEM.
        services.AddSingleton(new ReleaseSigner(config.GetSection("Content:Signing").Get<SigningOptions>() ?? new SigningOptions()));
        services.AddScoped<ReleasePublisher>();
        services.AddScoped<IMediaUsageReader, MediaUsageReader>();
        services.AddScoped<IQuestionAccessReader, QuestionAccessReader>();
        // Default until F06 exists (nobody is premium unless configured). F06 swaps it with services.Replace(...).
        services.TryAddSingleton<IEntitlementReader, StubEntitlementReader>();
        return services;
    }

    public static IEndpointRouteBuilder MapContentEndpoints(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        CmsEndpoints.Map(routes);
        PublicEndpoints.Map(routes);
        ReportEndpoints.Map(routes);
        return routes;
    }
}
