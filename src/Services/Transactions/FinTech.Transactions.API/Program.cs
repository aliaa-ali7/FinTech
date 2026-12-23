using FinTech.BuildingBlocks.Application;
using FinTech.BuildingBlocks.Web;
using FinTech.BuildingBlocks.Web.Authentication;
using FinTech.Transactions.API.Endpoints;
using FinTech.Transactions.Infrastructure;
using ApplicationAssembly = FinTech.Transactions.Application.AssemblyReference;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddJwtAuthentication();
builder.Services.AddCqrs(ApplicationAssembly.Assembly);
builder.Services.AddTransactionsInfrastructure(builder.Configuration);
builder.Services.AddOpenApi(options => options.AddBearerSecurity());

var app = builder.Build();

app.UseServiceDefaults();
app.UseJwtAuthentication();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "FinTech Transactions API v1");
        options.RoutePrefix = "swagger";
    });

    await app.Services.MigrateTransactionsDatabaseAsync();
}

app.MapTransactionEndpoints();

app.Run();
