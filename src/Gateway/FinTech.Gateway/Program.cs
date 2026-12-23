using FinTech.BuildingBlocks.Web;

// API Gateway: the single public entry point for the frontend. Routes live in the "ReverseProxy"
// configuration section. Only public /api/* paths are routed; /internal/* has no route, so the
// gateway answers 404 for it and internal endpoints stay reachable only inside the network.
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

// The correlation id middleware writes the id into the request headers, so YARP forwards it.
app.UseServiceDefaults();
app.MapReverseProxy();

app.Run();
