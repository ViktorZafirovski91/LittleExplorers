using System.Net.Http.Json;
using System.Text.RegularExpressions;
using LittleExplorers.Modules.Identity.Email;
using Microsoft.AspNetCore.Hosting;

namespace LittleExplorers.Identity.Tests;

/// <summary>ADR-0014: confirmation and reset emails link to the web portal (hash routes) and keep the code for the app.</summary>
public sealed class EmailLinkTests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    private const string Portal = "https://app.example.test";

    [Fact]
    public void Links_are_built_with_encoded_values_and_ignore_a_missing_or_invalid_base()
    {
        var id = Guid.NewGuid();
        var o = new EmailOptions { WebBaseUrl = " https://app.example.test/portal/ " };
        Assert.Equal($"https://app.example.test/portal/#/confirm-email?userId={id}&token=a-b_c", EmailLinks.Confirm(o, id, "a-b_c"));
        Assert.Equal("https://app.example.test/portal/#/reset-password?email=a%2Bb%40x.test&token=t%26k", EmailLinks.ResetPassword(o, "a+b@x.test", "t&k"));
        foreach (var bad in new string?[] { null, "", "   ", "app.example.test", "javascript:alert(1)", "ftp://x.test" })
            Assert.Null(EmailLinks.Confirm(new EmailOptions { WebBaseUrl = bad }, id, "c"));
    }

    [Fact]
    public async Task Confirmation_and_reset_emails_contain_a_working_web_link_and_the_app_code()
    {
        using var web = factory.WithWebHostBuilder(b => b.UseSetting("Identity:Email:WebBaseUrl", Portal));
        var client = web.CreateClient();
        var email = $"parent+tag-{Guid.NewGuid():N}@example.test"; // '+' must be percent-encoded in the link
        (await client.PostAsJsonAsync("/api/v1/auth/register",
            new { email, password = IdentityApiFactory.Password, acceptTerms = true, policyVersion = "2026-12" })).EnsureSuccessStatusCode();
        var mail = factory.Emails.Sent.Last(m => m.To == email && m.Subject.StartsWith("Confirm", StringComparison.Ordinal));
        var link = Regex.Match(mail.Body, @"(https://\S+)").Groups[1].Value;
        var userId = Regex.Match(mail.Body, @"userId: (\S+)").Groups[1].Value;
        var code = Regex.Match(mail.Body, @"code: (\S+)").Groups[1].Value;
        Assert.Equal($"{Portal}/#/confirm-email?userId={userId}&token={code}", link);

        (await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new { userId, code })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email })).EnsureSuccessStatusCode();
        var reset = factory.Emails.Sent.Last(m => m.To == email && m.Subject.StartsWith("Reset", StringComparison.Ordinal));
        var resetLink = Regex.Match(reset.Body, @"(https://\S+)").Groups[1].Value;
        var resetCode = Regex.Match(reset.Body, @"code: (\S+)").Groups[1].Value;
        Assert.Equal($"{Portal}/#/reset-password?email={Uri.EscapeDataString(email)}&token={resetCode}", resetLink);
        Assert.DoesNotContain("+", resetLink, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_a_web_base_url_emails_have_no_link()
    {
        var (client, email) = await factory.SignedInParentAsync();
        await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
        var mail = factory.Emails.Sent.Last(m => m.To == email && m.Subject.StartsWith("Reset", StringComparison.Ordinal));
        Assert.DoesNotContain("http", mail.Body, StringComparison.Ordinal);
    }
}
