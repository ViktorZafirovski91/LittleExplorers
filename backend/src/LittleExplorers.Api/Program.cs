using LittleExplorers.Modules.Billing;
using LittleExplorers.Modules.Content;
using LittleExplorers.Modules.Identity;
using LittleExplorers.Modules.Learning;
using LittleExplorers.Modules.Media;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o => o.SwaggerDoc("v1", new() { Title = "Little Explorers API", Version = "v1" }));
builder.Services.AddHealthChecks();

builder.Services
    .AddIdentityModule(builder.Configuration)
    .AddContentModule()
    .AddLearningModule()
    .AddBillingModule()
    .AddMediaModule();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRateLimiter();
app.UseAuthentication();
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
