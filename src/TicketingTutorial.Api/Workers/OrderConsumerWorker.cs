using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.EntityFrameworkCore;
using TicketingTutorial.Api.Contracts;
using TicketingTutorial.Api.Data;

namespace TicketingTutorial.Api.Workers;

public class OrderConsumerWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<OrderConsumerWorker> _logger;

    public OrderConsumerWorker(
        IServiceScopeFactory scopeFactory,
        IConfiguration config,
        ILogger<OrderConsumerWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        var bootstrapServers = _config["Kafka:BootstrapServers"]!;
        var topic = _config["Kafka:OrderTopic"]!;

        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = bootstrapServers,
            GroupId = "tutorial-order-writer-group",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // 啟動訂閱前，先確保 Kafka Topic 已存在
                await EnsureTopicExistsAsync(bootstrapServers, topic);

                using var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
                consumer.Subscribe(topic);
                _logger.LogInformation("Kafka OrderConsumerWorker 已連線並訂閱 Topic: {Topic}", topic);

                while (!stoppingToken.IsCancellationRequested)
                {
                    var result = consumer.Consume(TimeSpan.FromSeconds(1));
                    if (result?.Message?.Value is null) continue;

                    var msg = JsonSerializer.Deserialize<OrderCreatedMessage>(result.Message.Value);
                    if (msg is not null)
                    {
                        using var scope = _scopeFactory.CreateScope();
                        var dbContext = scope.ServiceProvider.GetRequiredService<TicketDbContext>();

                        var exists = await dbContext.Orders.AnyAsync(o => o.OrderId == msg.OrderId, stoppingToken);
                        if (!exists)
                        {
                            dbContext.Orders.Add(new OrderEntity
                            {
                                OrderId = msg.OrderId,
                                UserId = msg.UserId,
                                EventId = msg.EventId,
                                Quantity = msg.Quantity,
                                TotalAmount = msg.TotalAmount,
                                Status = "PendingPayment",
                                CreatedAt = msg.CreatedAt
                            });
                            await dbContext.SaveChangesAsync(stoppingToken);
                            _logger.LogInformation("已從 Kafka 消費並寫入 PostgreSQL 訂單：{OrderId} (User: {UserId})", msg.OrderId, msg.UserId);
                        }
                    }

                    consumer.Commit(result);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("等待 Kafka 連線中：{Message}", ex.Message);
                await Task.Delay(5000, stoppingToken);
            }
        }
    }

    private async Task EnsureTopicExistsAsync(string bootstrapServers, string topicName)
    {
        using var adminClient = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = bootstrapServers
        }).Build();

        try
        {
            await adminClient.CreateTopicsAsync(new[]
            {
                new TopicSpecification
                {
                    Name = topicName,
                    NumPartitions = 1,
                    ReplicationFactor = 1
                }
            });
            _logger.LogInformation("已自動建立 Kafka Topic: {Topic}", topicName);
        }
        catch (CreateTopicsException ex) when (ex.Results.All(r => r.Error.Code == ErrorCode.TopicAlreadyExists))
        {
            // Topic 已經存在，直接忽略即可
        }
    }
}
