using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrderService.Worker.Processing;
using OrderSystem.Contracts;
using OrderSystem.Infrastructure.Data;
using OrderSystem.Infrastructure.Entities;

namespace OrderSystem.Tests;

public class OrderProcessorTests
{
    private static OrderDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<OrderDbContext>()
            .UseInMemoryDatabase($"order-tests-{Guid.NewGuid()}")
            .Options;
        return new OrderDbContext(options);
    }

    private static OrderProcessor CreateProcessor(
        OrderDbContext db,
        FakeOrderMessagePublisher publisher,
        int maxRetries = 3) =>
        new(
            db,
            publisher,
            Options.Create(new OrderProcessingOptions
            {
                ProcessingDelayMs = 0,
                MaxRetries = maxRetries
            }),
            NullLogger<OrderProcessor>.Instance);

    private static async Task<Order> SeedOrderAsync(
        OrderDbContext db,
        string customerName,
        OrderStatus status = OrderStatus.Pending)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            OrderCode = $"ORD-TEST-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            CustomerName = customerName,
            ShippingAddress = "Thái Nguyên",
            Status = status,
            TotalAmount = 500000
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    [Fact]
    public async Task ProcessAsync_ValidOrder_TransitionsToCompletedAndPublishesEvents()
    {
        await using var db = CreateDbContext();
        var publisher = new FakeOrderMessagePublisher();
        var order = await SeedOrderAsync(db, "Nguyễn Thành Long");
        var processor = CreateProcessor(db, publisher);

        var outcome = await processor.ProcessAsync(
            new ProcessOrderMessage(order.Id, order.OrderCode, order.CustomerName, order.TotalAmount));

        Assert.Equal(OrderProcessOutcome.Completed, outcome);
        var updated = await db.Orders.Include(o => o.History).FirstAsync(o => o.Id == order.Id);
        Assert.Equal(OrderStatus.Completed, updated.Status);
        Assert.Equal(2, updated.History.Count);
        Assert.Equal([OrderStatus.Processing, OrderStatus.Completed], publisher.StatusEvents.Select(e => e.NewStatus));
    }

    [Fact]
    public async Task ProcessAsync_DuplicateDeliveryOnCompletedOrder_SkipsIdempotently()
    {
        await using var db = CreateDbContext();
        var publisher = new FakeOrderMessagePublisher();
        var order = await SeedOrderAsync(db, "Nguyễn Thành Long", OrderStatus.Completed);
        var processor = CreateProcessor(db, publisher);

        var outcome = await processor.ProcessAsync(
            new ProcessOrderMessage(order.Id, order.OrderCode, order.CustomerName, order.TotalAmount));

        Assert.Equal(OrderProcessOutcome.SkippedIdempotent, outcome);
        Assert.Empty(publisher.StatusEvents);
        Assert.Empty(publisher.ProcessMessages);
    }

    [Fact]
    public async Task ProcessAsync_BusinessFailureKeyword_MarksFailedAndRoutesToDeadLetter()
    {
        await using var db = CreateDbContext();
        var publisher = new FakeOrderMessagePublisher();
        var order = await SeedOrderAsync(db, "Khách Test [fail]");
        var processor = CreateProcessor(db, publisher);

        var outcome = await processor.ProcessAsync(
            new ProcessOrderMessage(order.Id, order.OrderCode, order.CustomerName, order.TotalAmount));

        Assert.Equal(OrderProcessOutcome.DeadLetter, outcome);
        var updated = await db.Orders.FirstAsync(o => o.Id == order.Id);
        Assert.Equal(OrderStatus.Failed, updated.Status);
        Assert.NotNull(updated.FailureReason);
        Assert.Equal(OrderStatus.Failed, publisher.StatusEvents.Last().NewStatus);
    }

    [Fact]
    public async Task ProcessAsync_TransientFailureOnAttempt1_RetriesAndSucceedsOnAttempt2()
    {
        await using var db = CreateDbContext();
        var publisher = new FakeOrderMessagePublisher();
        var order = await SeedOrderAsync(db, "Khách Test [transient]");
        var processor = CreateProcessor(db, publisher);

        var attempt1 = await processor.ProcessAsync(
            new ProcessOrderMessage(order.Id, order.OrderCode, order.CustomerName, order.TotalAmount, Attempt: 1));

        Assert.Equal(OrderProcessOutcome.Retry, attempt1);
        Assert.Single(publisher.ProcessMessages);
        Assert.Equal(2, publisher.ProcessMessages[0].Attempt);

        var attempt2 = await processor.ProcessAsync(publisher.ProcessMessages[0]);

        Assert.Equal(OrderProcessOutcome.Completed, attempt2);
        var updated = await db.Orders.FirstAsync(o => o.Id == order.Id);
        Assert.Equal(OrderStatus.Completed, updated.Status);
        Assert.Equal(1, updated.RetryCount);
    }

    [Fact]
    public async Task ProcessAsync_MissingOrder_ReturnsNotFound()
    {
        await using var db = CreateDbContext();
        var publisher = new FakeOrderMessagePublisher();
        var processor = CreateProcessor(db, publisher);

        var outcome = await processor.ProcessAsync(
            new ProcessOrderMessage(Guid.NewGuid(), "ORD-404", "Ai đó", 1000));

        Assert.Equal(OrderProcessOutcome.NotFound, outcome);
    }
}
