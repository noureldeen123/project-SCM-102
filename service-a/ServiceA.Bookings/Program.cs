using System.Text;
using CoreWCF;
using CoreWCF.Configuration;
using CoreWCF.Description;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using ServiceA.Bookings.Protos;
using ServiceA.Bookings.Services;
using ServiceA.Bookings.Soap;
using ServiceA.Bookings.WebSockets;

var builder = WebApplication.CreateBuilder(args);

var capacityGrpcUrl = builder.Configuration["CapacityGrpc:Url"] ?? "http://localhost:5045";

builder.Services.AddSingleton<BookingStore>();
builder.Services.AddSingleton(_ =>
{
    var channel = GrpcChannel.ForAddress(capacityGrpcUrl);
    return new CapacityService.CapacityServiceClient(channel);
});

var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtKey = jwtSection["Key"] ?? throw new InvalidOperationException("JWT Key is missing.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSection["Issuer"],
            ValidAudience = jwtSection["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromSeconds(15)
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddServiceModelServices();
builder.Services.AddServiceModelMetadata();
builder.Services.AddSingleton<AvailabilitySoapService>();
builder.Services.AddSingleton<BookingWebSocketManager>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseWebSockets();

app.Map("/ws/bookings", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync("Expected a WebSocket connection.");
        return;
    }

    var manager = context.RequestServices.GetRequiredService<BookingWebSocketManager>();
    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    await manager.HandleConnectionAsync(socket, context.RequestAborted);
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.UseServiceModel(serviceBuilder =>
{
    serviceBuilder.AddService<AvailabilitySoapService>(options =>
    {
        options.DebugBehavior.IncludeExceptionDetailInFaults = true;
    });

    serviceBuilder.AddServiceEndpoint<AvailabilitySoapService, IAvailabilitySoapService>(
        new BasicHttpBinding(),
        "/soap/availability.svc");

    var metadataBehavior = app.Services.GetRequiredService<ServiceMetadataBehavior>();
    metadataBehavior.HttpGetEnabled = true;
});

app.Run();