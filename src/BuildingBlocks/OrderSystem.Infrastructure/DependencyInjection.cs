using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderSystem.Infrastructure.Data;
using OrderSystem.Infrastructure.Messaging;

namespace OrderSystem.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddOrderDbContext(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("OrderDb")
            ?? "Host=localhost;Port=5432;Database=order_system;Username=postgres;Password=postgres";

        services.AddDbContext<OrderDbContext>(options => options.UseNpgsql(connectionString));
        return services;
    }

    public static IServiceCollection AddRabbitMqMessaging(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var section = configuration.GetSection(RabbitMqOptions.SectionName);
        var options = new RabbitMqOptions
        {
            Host = section["Host"] ?? "localhost",
            Port = int.TryParse(section["Port"], out var port) ? port : 5672,
            UserName = section["UserName"] ?? "guest",
            Password = section["Password"] ?? "guest",
            VirtualHost = section["VirtualHost"] ?? "/"
        };

        services.AddSingleton(Options.Create(options));
        services.AddSingleton<RabbitMqConnectionManager>();
        services.AddSingleton<IOrderMessagePublisher, RabbitMqOrderMessagePublisher>();
        return services;
    }
}
