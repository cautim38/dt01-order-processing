using NotificationService.Hubs;
using NotificationService.Services;
using OrderSystem.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddRabbitMqMessaging(builder.Configuration);
builder.Services.AddHostedService<OrderStatusEventConsumer>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.SetIsOriginAllowed(_ => true)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

var app = builder.Build();

app.UseCors();

app.MapGet("/health", () => Results.Ok(new
{
    service = "NotificationService",
    status = "Healthy",
    timestampUtc = DateTimeOffset.UtcNow
}));

app.MapHub<OrderNotificationHub>("/hubs/orders");

app.Run();
