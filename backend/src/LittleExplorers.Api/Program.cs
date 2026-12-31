using LittleExplorers.Modules.Billing;
using LittleExplorers.Api;
using Microsoft.AspNetCore.HttpOverrides;
using LittleExplorers.Modules.Content;
using LittleExplorers.Modules.Identity;
using LittleExplorers.Modules.Identity.Services;
using LittleExplorers.Modules.Learning;
using LittleExplorers.Modules.Media;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o => o.SwaggerDoc("v1", new() { Title = "Little Explorers API", Version = "v1" }));
builder.Services.AddHealthChecks();

builder.Services
    .AddIdentityModule(builder.Configuration)
    .AddContentModule(builder.Configuration)
    .AddLearningModule(builder.Configuration)
    .AddBillingModule(builder.Configuration)
    .AddMediaModule(builder.Configuration);

builder.Services.Configure<ForwardedHeadersOptions>(o => ForwardedHeadersConfig.Apply(o, builder.Configuration));

// Minimal-API binding errors (400) answer like Production in Development too; the developer exception page would echo the
// request headers, including Authorization (QA D6).
builder.Services.Configure<Microsoft.AspNetCore.Routing.RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Only loopback proxies are trusted by default; set the ForwardedHeaders config section (see SCAFFOLD.md) for the real proxy.
app.UseForwardedHeaders();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    await next();
});
app.UseAccountNoStore();
app.UseAuthentication();
app.UseRateLimiter(); // after authentication: the sensitive policy partitions by account
app.UseAuthorization();

app.MapHealthChecks("/health");

var v1 = app.MapGroup("/api/v1");
v1.MapGet("/", () => Results.Ok(new { name = "Little Explorers API", version = "v1" }));
v1.MapIdentityEndpoints();
v1.MapContentEndpoints();
v1.MapLearningEndpoints();
v1.MapBillingEndpoints();
v1.MapMediaEndpoints();

app.Run();

/// <summary>Exposed so integration tests can host the API.</summary>
public partial class Program;
