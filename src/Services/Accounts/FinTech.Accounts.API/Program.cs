using FinTech.Accounts.Application;
using FinTech.BuildingBlocks.Application;
using FinTech.BuildingBlocks.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddCqrs(AssemblyReference.Assembly);
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseServiceDefaults();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "FinTech Accounts API v1");
        options.RoutePrefix = "swagger";
    });
}

app.Run();
