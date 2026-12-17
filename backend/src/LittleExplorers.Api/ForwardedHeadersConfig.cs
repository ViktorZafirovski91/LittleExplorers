using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace LittleExplorers.Api;

/// <summary>
/// Applies the optional <c>ForwardedHeaders</c> config section (KnownProxies, KnownNetworks, ForwardLimit)
/// to <see cref="ForwardedHeadersOptions"/>. With no config the framework default stays: loopback proxies only.
/// Proxies are never trusted implicitly; invalid entries throw so startup fails with a clear message.
/// </summary>
public static class ForwardedHeadersConfig
{
    public const string SectionName = "ForwardedHeaders";

    public static void Apply(ForwardedHeadersOptions options, IConfiguration configuration)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        var section = configuration.GetSection(SectionName);

        foreach (var value in Entries(section, "KnownProxies"))
        {
            if (!IPAddress.TryParse(value, out var ip))
                throw Invalid("KnownProxies", value, "an IP address such as 10.0.0.5");
            options.KnownProxies.Add(ip);
        }

        foreach (var value in Entries(section, "KnownNetworks"))
        {
            options.KnownNetworks.Add(ParseNetwork(value));
        }

        var limit = section["ForwardLimit"];
        if (!string.IsNullOrWhiteSpace(limit))
        {
            if (!int.TryParse(limit, out var n) || n < 1)
                throw Invalid("ForwardLimit", limit, "an integer >= 1");
            options.ForwardLimit = n;
        }
    }

    private static IEnumerable<string> Entries(IConfigurationSection section, string key) =>
        section.GetSection(key).GetChildren().Select(c => c.Value ?? "");

    private static Microsoft.AspNetCore.HttpOverrides.IPNetwork ParseNetwork(string value)
    {
        var parts = value.Split('/');
        if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var prefix)
            || !int.TryParse(parts[1], out var length)
            || length < 0 || length > prefix.GetAddressBytes().Length * 8)
            throw Invalid("KnownNetworks", value, "a CIDR such as 10.0.0.0/8");
        if (length == 0)
            throw Invalid("KnownNetworks", value, "a CIDR with a prefix length of at least 1 (a /0 network would trust every peer)");
        return new Microsoft.AspNetCore.HttpOverrides.IPNetwork(prefix, length);
    }

    private static InvalidOperationException Invalid(string key, string value, string expected) =>
        new($"Invalid {SectionName}:{key} value '{value}': expected {expected}.");
}
