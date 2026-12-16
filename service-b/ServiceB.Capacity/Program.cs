using ServiceB.Capacity.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<CapacityStore>();
builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<CapacityGrpcService>();
app.MapGet("/", () => "ServiceB Capacity gRPC server is running.");

app.Run();