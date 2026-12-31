using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;

namespace LittleExplorers.Modules.Identity.Services;

/// <summary>Response and request limits for the account endpoints (QA D11).</summary>
public static class AccountHardening
{
    /// <summary>Account JSON bodies are tiny; a larger one is refused before it is read.</summary>
    public const long MaxBodyBytes = 64 * 1024;

    private static readonly string[] NoStorePrefixes = ["/api/v1/auth", "/api/v1/family", "/api/v1/account", "/api/v1/profiles"];

    internal static bool IsNoStorePath(PathString path) =>
        NoStorePrefixes.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase));

    /// <summary>Tokens, the export and family data must never be stored by a browser or proxy cache.</summary>
    public static IApplicationBuilder UseAccountNoStore(this IApplicationBuilder app) =>
        app.Use(async (ctx, next) =>
        {
            if (IsNoStorePath(ctx.Request.Path))
                ctx.Response.OnStarting(static state =>
                {
                    var headers = ((HttpContext)state).Response.Headers;
                    headers.CacheControl = "no-store";
                    headers.Pragma = "no-cache";
                    return Task.CompletedTask;
                }, ctx);
            await next();
        });

    internal static RouteGroupBuilder WithAccountBodyLimit(this RouteGroupBuilder g) =>
        g.WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes));
}

/// <summary>
/// Production must not start without a real email provider (ADR-0003, SECURITY_CHECKLIST section 1): a missing sender would
/// otherwise surface as a 500 on the first registration. Development uses the file sender and is not checked.
/// </summary>
internal sealed class EmailProviderStartupCheck(IServiceProvider services, IHostEnvironment env) : IHostedService
{
    public const string Message =
        "No email provider is configured for this environment. Register an IEmailSender (see docs/01_ARCHITECTURE/DECISION_PAPERS/04_EMAIL_PROVIDER.md) before starting outside Development.";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (env.IsDevelopment()) return Task.CompletedTask;
        using var scope = services.CreateScope();
        try { scope.ServiceProvider.GetRequiredService<Email.IEmailSender>(); }
        catch (InvalidOperationException e) { throw new InvalidOperationException(Message, e); }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
