using System.Security.Claims;
using System.Threading.RateLimiting;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Domain;
using LittleExplorers.Modules.Identity.Email;
using LittleExplorers.Modules.Identity.Endpoints;
using LittleExplorers.Modules.Identity.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Identity;

/// <summary>Public entry point of the Identity module. Other modules must not reference this project (enforced by architecture tests).</summary>
public static class IdentityModule
{
    public const string Name = "Identity";
    internal const string AuthRateLimitPolicy = "identity-auth";
    internal const string SensitiveRateLimitPolicy = "identity-sensitive";

    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);

        services.Configure<FamilyOptions>(config.GetSection("Identity"));
        services.Configure<RefreshTokenOptions>(config.GetSection("Identity"));
        services.Configure<EmailOptions>(config.GetSection("Identity:Email"));
        services.TryAddSingleton(TimeProvider.System);

        var connection = config.GetConnectionString("Identity");
        if (!string.IsNullOrEmpty(connection))
            services.AddDbContext<IdentityDb>(o => o.UseNpgsql(connection));

        services.AddAuthentication(IdentityConstants.BearerScheme).AddBearerToken(IdentityConstants.BearerScheme, o =>
        {
            o.BearerTokenExpiration = TimeSpan.FromMinutes(15);
            // Refresh tokens are now stored and opaque (RefreshTokenService); this protector/expiry only validates legacy tickets (ADR-0010).
            o.RefreshTokenExpiration = TimeSpan.FromDays(30);
        });
        services.AddAuthorization();

        services.AddIdentityCore<FamilyAccount>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.SignIn.RequireConfirmedEmail = true;
                o.Password.RequiredLength = 10;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<IdentityDb>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        var authLimit = config.GetValue<int?>("Identity:AuthRequestsPerMinute") ?? 30;
        var sensitiveLimit = config.GetValue<int?>("Identity:SensitiveRequestsPerMinute") ?? 10;
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Password / PIN re-checks of a signed-in session: per account (falls back to the IP), tighter than the shared auth bucket (QA D5).
            o.AddPolicy(SensitiveRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = sensitiveLimit, Window = TimeSpan.FromMinutes(1) }));
            o.AddPolicy(AuthRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = authLimit, Window = TimeSpan.FromMinutes(1) }));
        });

        // The development sender writes tokens to disk, so it is never the production default.
        services.TryAddScoped<IEmailSender>(sp => sp.GetRequiredService<IHostEnvironment>().IsDevelopment()
            ? new FileEmailSender(sp.GetRequiredService<IOptions<EmailOptions>>())
            : throw new InvalidOperationException("No email provider configured. Register an IEmailSender for this environment."));
        services.TryAddScoped<IProfileLimitProvider, ConfiguredProfileLimitProvider>();
        services.TryAddSingleton<IPasswordTimingEqualizer, DummyHashTimingEqualizer>();
        services.AddHostedService<EmailProviderStartupCheck>();
        services.AddScoped<AccountPurger>();
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<IStaffDirectory, StaffDirectory>();
        services.AddScoped<IProfileDirectory, ProfileDirectory>();
        services.AddScoped<IFamilyDirectory, FamilyDirectory>();
        services.AddHostedService<StaffBootstrapper>();
        services.AddHostedService<AccountPurgeService>();
        return services;
    }

    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        AuthEndpoints.Map(routes);
        FamilyEndpoints.Map(routes);
        ProfileEndpoints.Map(routes);
        AdminEndpoints.Map(routes);
        return routes;
    }
}
