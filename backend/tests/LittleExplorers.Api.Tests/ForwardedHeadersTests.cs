using System.Net;
using LittleExplorers.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Api.Tests;

public class ForwardedHeadersTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static ForwardedHeadersOptions Apply(Dictionary<string, string?> values)
    {
        var options = new ForwardedHeadersOptions();
        ForwardedHeadersConfig.Apply(options, new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        return options;
    }

    [Fact]
    public void Empty_config_keeps_loopback_only_defaults()
    {
        var defaults = new ForwardedHeadersOptions();
        var options = Apply([]);
        Assert.Equal(defaults.KnownProxies, options.KnownProxies);
        Assert.Equal(defaults.KnownNetworks.Count, options.KnownNetworks.Count);
        Assert.Equal(defaults.ForwardLimit, options.ForwardLimit);
        Assert.DoesNotContain(IPAddress.Parse("10.1.2.3"), options.KnownProxies);
    }

    [Fact]
    public void Parses_proxies_networks_and_limit()
    {
        var options = Apply(new()
        {
            ["ForwardedHeaders:KnownProxies:0"] = "10.1.2.3",
            ["ForwardedHeaders:KnownNetworks:0"] = "172.16.0.0/12",
            ["ForwardedHeaders:ForwardLimit"] = "2",
        });
        Assert.Contains(IPAddress.Parse("10.1.2.3"), options.KnownProxies);
        Assert.Contains(options.KnownNetworks, n => n.Prefix.Equals(IPAddress.Parse("172.16.0.0")) && n.PrefixLength == 12);
        Assert.Equal(2, options.ForwardLimit);
    }

    [Theory]
    [InlineData("KnownProxies:0", "not-an-ip")]
    [InlineData("KnownNetworks:0", "10.0.0.0")]
    [InlineData("KnownNetworks:0", "10.0.0.0/33")]
    [InlineData("KnownNetworks:0", "bogus/8")]
    [InlineData("KnownNetworks:0", "0.0.0.0/0")]
    [InlineData("KnownNetworks:0", "::/0")]
    [InlineData("ForwardLimit", "0")]
    [InlineData("ForwardLimit", "abc")]
    public void Invalid_value_fails_with_clear_message(string key, string value)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Apply(new() { [$"ForwardedHeaders:{key}"] = value }));
        Assert.Contains($"ForwardedHeaders:{key.Split(':')[0]}", ex.Message);
        Assert.Contains(value, ex.Message);
    }

    [Fact]
    public async Task Trusted_proxy_yields_client_ip_from_X_Forwarded_For()
    {
        Assert.Equal("203.0.113.9", await ClientIpSeenByApp("10.1.2.3", trustedProxy: "10.1.2.3"));
    }

    [Fact]
    public async Task Untrusted_proxy_header_is_ignored()
    {
        Assert.Equal("10.9.9.9", await ClientIpSeenByApp("10.9.9.9", trustedProxy: "10.1.2.3"));
    }

    private async Task<string?> ClientIpSeenByApp(string peerIp, string trustedProxy)
    {
        string? seen = null;
        var client = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Identity", "Host=localhost;Database=unused");
            b.UseSetting("ForwardedHeaders:KnownProxies:0", trustedProxy);
            // Runs before the app pipeline: simulate the proxy as TCP peer, then observe the IP after forwarded-headers ran.
            b.ConfigureServices(s => s.AddSingleton<IStartupFilter>(new PeerIpFilter(IPAddress.Parse(peerIp), ip => seen = ip)));
        }).CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("X-Forwarded-For", "203.0.113.9");
        (await client.SendAsync(request)).EnsureSuccessStatusCode();
        return seen;
    }

    private sealed class PeerIpFilter(IPAddress peer, Action<string?> capture) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (ctx, nxt) =>
            {
                ctx.Connection.RemoteIpAddress = peer;
                await nxt();
                capture(ctx.Connection.RemoteIpAddress?.ToString());
            });
            next(app);
        };
    }
}
