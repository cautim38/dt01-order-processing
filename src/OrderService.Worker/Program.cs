using OrderService.Worker;
using OrderService.Worker.Processing;
using OrderSystem.Infrastructure;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOrderDbContext(builder.Configuration);
builder.Services.AddRabbitMqMessaging(builder.Configuration);
builder.Services.Configure<OrderProcessingOptions>(
    builder.Configuration.GetSection(OrderProcessingOptions.SectionName));
builder.Services.AddScoped<OrderProcessor>();
builder.Services.AddHostedService<OrderQueueWorker>();

var host = builder.Build();
host.Run();
