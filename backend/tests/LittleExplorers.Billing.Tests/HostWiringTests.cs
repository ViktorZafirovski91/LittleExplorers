using LittleExplorers.Modules.Billing;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LittleExplorers.Billing.Tests;

/// <summary>ADR-0009 sections 4 and 7: Billing must win over the stub whatever the registration order (guards the TryAdd risk).</summary>
public sealed class HostWiringTests
{
    private static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value))).Build();

    private static ServiceProvider Build(IConfiguration config, bool stubFirst)
    {
        var services = new ServiceCollection();
        services.AddSingleton(config);
        if (stubFirst) services.TryAddSingleton<IEntitlementReader, StubEntitlementReader>();
        services.AddBillingModule(config);
        services.TryAddSingleton<IEntitlementReader, StubEntitlementReader>(); // what Content does, in either order
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void With_a_database_the_reader_is_the_entitlement_service_in_any_order(bool stubFirst)
    {
        using var provider = Build(Config(("ConnectionStrings:Billing", "Host=unused")), stubFirst);
        using var scope = provider.CreateScope();
        Assert.IsType<EntitlementService>(scope.ServiceProvider.GetRequiredService<IEntitlementReader>());
    }

    [Fact]
    public void The_identity_connection_is_the_fallback_like_the_other_modules()
    {
        using var provider = Build(Config(("ConnectionStrings:Identity", "Host=unused")), stubFirst: true);
        using var scope = provider.CreateScope();
        Assert.IsType<EntitlementService>(scope.ServiceProvider.GetRequiredService<IEntitlementReader>());
    }

    [Fact]
    public void Without_a_database_the_stub_stays_and_its_flags_work()
    {
        using var provider = Build(Config(("Learning:AllPremiumOpen", "true")), stubFirst: false);
        using var scope = provider.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<IEntitlementReader>();
        Assert.IsType<StubEntitlementReader>(reader);
        Assert.True(reader.HasPremiumAsync(Guid.NewGuid()).GetAwaiter().GetResult());
    }

    [Fact]
    public async Task Without_a_database_one_clear_warning_is_logged_at_startup_and_with_a_database_none()
    {
        var logs = new CapturingLogs();
        var none = new ServiceCollection();
        var empty = Config();
        none.AddSingleton(empty);
        none.AddLogging(b => b.AddProvider(logs));
        none.AddBillingModule(empty);
        using var provider = none.BuildServiceProvider();
        foreach (var service in provider.GetServices<IHostedService>()) await service.StartAsync(CancellationToken.None);
        var warning = Assert.Single(logs.Warnings);
        Assert.Contains("Billing has no database connection", warning);

        var withDb = new ServiceCollection();
        var configured = Config(("ConnectionStrings:Billing", "Host=unused"));
        withDb.AddSingleton(configured);
        withDb.AddBillingModule(configured);
        using var other = withDb.BuildServiceProvider();
        Assert.Empty(other.GetServices<IHostedService>());
    }

    private sealed class CapturingLogs : ILoggerProvider
    {
        public List<string> Warnings { get; } = [];
        public ILogger CreateLogger(string categoryName) => new Capture(Warnings);
        public void Dispose() { }

        private sealed class Capture(List<string> warnings) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel == LogLevel.Warning) warnings.Add(formatter(state, exception));
            }
        }
    }

    [Fact]
    public void The_full_host_resolves_the_entitlement_service()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Identity", "Host=unused");
            b.ConfigureServices(s => s.RemoveAll<IHostedService>()); // no background work against the unused database
        });
        using var scope = factory.Services.CreateScope();
        Assert.IsType<EntitlementService>(scope.ServiceProvider.GetRequiredService<IEntitlementReader>());
    }

    [Fact]
    public void The_full_host_resolves_the_plan_based_profile_limit_not_the_configured_fallback()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Identity", "Host=unused");
            b.ConfigureServices(s => s.RemoveAll<IHostedService>());
        });
        using var scope = factory.Services.CreateScope();
        Assert.IsType<PlanLimitProvider>(scope.ServiceProvider.GetRequiredService<IProfileLimitProvider>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Billing_wins_the_profile_limit_in_any_order_and_Identitys_fallback_stays_without_a_database(bool fallbackFirst)
    {
        var withDb = Config(("ConnectionStrings:Billing", "Host=unused"));
        var services = new ServiceCollection();
        services.AddSingleton(withDb);
        if (fallbackFirst) services.TryAddScoped<IProfileLimitProvider, FallbackLimit>();
        services.AddBillingModule(withDb);
        services.TryAddScoped<IProfileLimitProvider, FallbackLimit>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = provider.CreateScope();
        Assert.IsType<PlanLimitProvider>(scope.ServiceProvider.GetRequiredService<IProfileLimitProvider>());

        var noDb = new ServiceCollection();
        var empty = Config();
        noDb.AddSingleton(empty);
        noDb.AddBillingModule(empty);
        noDb.TryAddScoped<IProfileLimitProvider, FallbackLimit>();
        using var plain = noDb.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var plainScope = plain.CreateScope();
        Assert.IsType<FallbackLimit>(plainScope.ServiceProvider.GetRequiredService<IProfileLimitProvider>());
    }

    private sealed class FallbackLimit : IProfileLimitProvider
    {
        public Task<int> GetLimitAsync(Guid familyId, CancellationToken ct = default) => Task.FromResult(1);
    }

    [Theory]
    [InlineData(EntitlementPlan.Free, 1)]
    [InlineData(EntitlementPlan.Premium, 1)]
    [InlineData(EntitlementPlan.Family, 4)]
    public void Plan_limits_match_the_accepted_defaults(EntitlementPlan plan, int expected) =>
        Assert.Equal(expected, PlanLimits.MaxProfiles(plan));
}
