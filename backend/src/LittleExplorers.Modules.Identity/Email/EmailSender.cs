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
