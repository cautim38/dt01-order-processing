using Microsoft.EntityFrameworkCore;
using OrderService.Api.Services;
using OrderSystem.Contracts;
using OrderSystem.Infrastructure;
using OrderSystem.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOrderDbContext(builder.Configuration);
builder.Services.AddRabbitMqMessaging(builder.Configuration);
builder.Services.AddScoped<OrderApplicationService>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    if (db.Database.IsRelational())
    {
        await db.Database.EnsureCreatedAsync();
    }
}

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new
{
    service = "OrderService.Api",
    status = "Healthy",
    timestampUtc = DateTimeOffset.UtcNow
}));

app.MapGet("/api/config", (IConfiguration config) => Results.Ok(new
{
    notificationHubUrl = config["ClientConfig:NotificationHubUrl"] ?? "http://localhost:5104/hubs/orders",
    project = "Đề tài 01 - Hệ thống xử lý đơn hàng và thông báo trạng thái phân tán",
    student = "Nguyễn Thành Long - DTC245200171"
}));

app.MapPost("/api/orders", async (
    CreateOrderRequest? request,
    OrderApplicationService service,
    CancellationToken ct) =>
{
    var errors = OrderApplicationService.ValidateCreateRequest(request);
    if (errors.Count > 0)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["order"] = [.. errors]
        });
    }

    var created = await service.CreateOrderAsync(request!, ct);
    return Results.Created($"/api/orders/{created.Id}", created);
});

app.MapGet("/api/orders", async (OrderApplicationService service, CancellationToken ct) =>
    Results.Ok(await service.GetOrdersAsync(ct)));

app.MapGet("/api/orders/{id:guid}", async (Guid id, OrderApplicationService service, CancellationToken ct) =>
{
    var order = await service.GetOrderByIdAsync(id, ct);
    return order is null ? Results.NotFound() : Results.Ok(order);
});

app.MapPost("/api/orders/{id:guid}/requeue", async (
    Guid id,
    OrderApplicationService service,
    CancellationToken ct) =>
{
    var (found, invalidState, order) = await service.RequeueFailedOrderAsync(id, ct);
    if (!found)
    {
        return Results.NotFound();
    }

    if (invalidState)
    {
        return Results.Conflict(new
        {
            message = "Chỉ có thể gửi lại hàng đợi đối với đơn hàng đang ở trạng thái Failed.",
            order
        });
    }

    return Results.Ok(order);
});

app.Run();

public partial class Program { }
