using FinTech.BuildingBlocks.Application;
using FinTech.BuildingBlocks.Web;
using FinTech.BuildingBlocks.Web.Authentication;
using FinTech.BuildingBlocks.Web.Startup;
using FinTech.Identity.API.Endpoints;
using FinTech.Identity.Infrastructure;
using FinTech.Identity.Infrastructure.Persistence;
using ApplicationAssembly = FinTech.Identity.Application.AssemblyReference;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddJwtAuthentication();
builder.Services.AddCqrs(ApplicationAssembly.Assembly);
builder.Services.AddIdentityInfrastructure(builder.Configuration);
builder.Services.AddOpenApi(options => options.AddBearerSecurity());

var app = builder.Build();

app.UseServiceDefaults();
app.UseJwtAuthentication();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "FinTech Identity API v1");
        options.RoutePrefix = "swagger";
    });
}

app.MapAuthEndpoints();

await app.RetryOnStartupAsync(
    "Identity database initialization",
    ct => app.Services.InitializeIdentityDatabaseAsync(applyMigrations: app.Environment.IsDevelopment(), ct));

app.Run();
