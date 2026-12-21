using FinTech.BuildingBlocks.Web;

// API Gateway. Reverse-proxy routing (YARP) is added in a later phase.
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

var app = builder.Build();

app.UseServiceDefaults();

app.Run();
