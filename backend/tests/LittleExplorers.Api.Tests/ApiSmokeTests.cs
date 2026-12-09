using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LittleExplorers.Api.Tests;

public class ApiSmokeTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    // Npgsql connects lazily, so a placeholder connection string is enough for routes that don't touch the database.
    private readonly HttpClient _client = factory
        .WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Identity", "Host=localhost;Database=unused"))
        .CreateClient();

    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        var response = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Versioned_root_identifies_the_api()
    {
        var response = await _client.GetAsync("/api/v1/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Little Explorers API", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unknown_route_returns_404()
    {
        var response = await _client.GetAsync("/api/v1/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
