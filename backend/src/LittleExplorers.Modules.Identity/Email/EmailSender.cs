using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Identity.Email;

/// <summary>Sends transactional email. The real provider is chosen later behind this interface.</summary>
public interface IEmailSender
{
    Task SendAsync(string recipient, string subject, string body, CancellationToken ct = default);
}

public sealed class EmailOptions
{
    /// <summary>Development outbox directory used by <see cref="FileEmailSender"/>.</summary>
    public string OutboxPath { get; set; } = "outbox";

    /// <summary>
    /// Public address of the parent web portal (ADR-0014), e.g. https://app.example.com. When set, confirmation and
    /// password-reset emails carry a link into it (hash routes, so the token stays out of server logs); empty = no link.
    /// </summary>
    public string? WebBaseUrl { get; set; }
}

/// <summary>Builds the web-portal links put into emails. The portal uses hash routing: <c>{base}/#/route?query</c>.</summary>
public static class EmailLinks
{
    public static string? Confirm(EmailOptions o, Guid userId, string code) =>
        Build(o, "confirm-email", ("userId", userId.ToString()), ("token", code));

    public static string? ResetPassword(EmailOptions o, string email, string code) =>
        Build(o, "reset-password", ("email", email), ("token", code));

    private static string? Build(EmailOptions o, string route, params (string Key, string Value)[] query)
    {
        if (!Uri.TryCreate(o.WebBaseUrl?.Trim(), UriKind.Absolute, out var b) || b.Scheme is not ("http" or "https")) return null;
        var origin = b.GetLeftPart(UriPartial.Path).TrimEnd('/');
        var q = string.Join('&', query.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
        return $"{origin}/#/{route}?{q}";
    }
}

/// <summary>Development sender: writes each email to a file. Not for production.</summary>
public sealed class FileEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(string recipient, string subject, string body, CancellationToken ct = default)
    {
        var dir = options.Value.OutboxPath;
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(file, $"To: {recipient}\nSubject: {subject}\n\n{body}\n", ct);
    }
}
