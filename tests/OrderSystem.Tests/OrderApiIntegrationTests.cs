using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderSystem.Contracts;
using OrderSystem.Infrastructure.Data;
using OrderSystem.Infrastructure.Entities;
using OrderSystem.Infrastructure.Messaging;

namespace OrderSystem.Tests;

public class OrderApiIntegrationTests : IClassFixture<OrderApiWebFactory>
{
    private readonly OrderApiWebFactory _factory;

    public OrderApiIntegrationTests(OrderApiWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task PostOrders_ValidRequest_CreatesPendingOrderAndPublishesMessage()
    {
        var client = _factory.CreateClient();
        var request = new CreateOrderRequest(
            "Nguyễn Thành Long",
            "TP. Thái Nguyên",
            [new OrderItemRequest("Bàn phím cơ", 2, 750000)],
            "Giao nhanh");

        var response = await client.PostAsJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<OrderResponse>();
        Assert.NotNull(created);
        Assert.Equal(OrderStatus.Pending, created.Status);
        Assert.Equal(1500000, created.TotalAmount);
        Assert.Contains(_factory.Publisher.ProcessMessages, m => m.OrderId == created.Id);

        var fetched = await client.GetFromJsonAsync<OrderResponse>($"/api/orders/{created.Id}");
        Assert.NotNull(fetched);
        Assert.Equal(created.OrderCode, fetched.OrderCode);
        Assert.Single(fetched.Items);
        Assert.Single(fetched.History);
    }

    [Fact]
    public async Task PostOrders_EmptyItems_ReturnsBadRequestValidationProblem()
    {
        var client = _factory.CreateClient();
        var request = new CreateOrderRequest("Long", "Thái Nguyên", []);

        var response = await client.PostAsJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RequeueOrder_FailedOrder_TransitionsToPendingAndRepublishes()
    {
        var client = _factory.CreateClient();
        Guid failedId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
            var order = new Order
            {
                Id = Guid.NewGuid(),
                OrderCode = $"ORD-FAIL-{Guid.NewGuid().ToString("N")[..5]}",
                CustomerName = "Test Requeue",
                ShippingAddress = "ICTU",
                Status = OrderStatus.Failed,
                FailureReason = "Simulated error",
                TotalAmount = 200000
            };
            db.Orders.Add(order);
            await db.SaveChangesAsync();
            failedId = order.Id;
        }

        var response = await client.PostAsync($"/api/orders/{failedId}/requeue", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var requeued = await response.Content.ReadFromJsonAsync<OrderResponse>();
        Assert.NotNull(requeued);
        Assert.Equal(OrderStatus.Pending, requeued.Status);
        Assert.Contains(_factory.Publisher.ProcessMessages, m => m.OrderId == failedId);
    }
}

public sealed class OrderApiWebFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"order-api-test-{Guid.NewGuid()}";
    internal FakeOrderMessagePublisher Publisher { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var efDescriptors = services
                .Where(d =>
                    d.ServiceType == typeof(DbContextOptions<OrderDbContext>) ||
                    d.ServiceType == typeof(OrderDbContext) ||
                    (d.ServiceType.IsGenericType &&
                     d.ServiceType.Name.Contains("DbContextOptionsConfiguration", StringComparison.Ordinal)))
                .ToList();
            foreach (var descriptor in efDescriptors)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<OrderDbContext>(options =>
                options.UseInMemoryDatabase(_dbName));

            services.RemoveAll<IOrderMessagePublisher>();
            services.AddSingleton<IOrderMessagePublisher>(Publisher);
        });
    }
}
