using FinTech.Accounts.API.Endpoints;
using FinTech.Accounts.Infrastructure;
using FinTech.BuildingBlocks.Application;
using FinTech.BuildingBlocks.Web;
using FinTech.BuildingBlocks.Web.Authentication;
using FinTech.BuildingBlocks.Web.Startup;
using ApplicationAssembly = FinTech.Accounts.Application.AssemblyReference;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddJwtAuthentication();
builder.AddInternalApiKeyAuthentication();
builder.Services.AddCqrs(ApplicationAssembly.Assembly);
builder.Services.AddAccountsInfrastructure(builder.Configuration);
builder.Services.AddOpenApi(options => options.AddBearerSecurity());

var app = builder.Build();

app.UseServiceDefaults();
app.UseJwtAuthentication();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "FinTech Accounts API v1");
        options.RoutePrefix = "swagger";
    });

    await app.RetryOnStartupAsync("Accounts database migration", app.Services.MigrateAccountsDatabaseAsync);
}

app.MapAccountEndpoints();
app.MapInternalAccountEndpoints();

app.Run();
