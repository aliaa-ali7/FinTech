// API Gateway. Reverse-proxy routing (YARP) is added in a later phase.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapHealthChecks("/health");

app.Run();
