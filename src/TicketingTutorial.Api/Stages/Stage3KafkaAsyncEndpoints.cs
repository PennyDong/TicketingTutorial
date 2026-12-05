using System.Text.Json;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using TicketingTutorial.Api.Contracts;
using TicketingTutorial.Api.Data;

namespace TicketingTutorial.Api.Stages;

public static class Stage3KafkaAsyncEndpoints
{
    private const string EventId = "concert-vip-2026";
    private const string StockKey = $"stage3:stock:{EventId}";

    public static void MapStage3Endpoints(this WebApplication app)
    {
        var group = app.MapGroup("/stage3").WithTags("Stage 3: Kafka 非同步建單（削峰填谷）");

        group.MapPost("/init", async (IConnectionMultiplexer redis, TicketDbContext dbContext) =>
        {
            var db = redis.GetDatabase();
            var server = redis.GetServer(redis.GetEndPoints().First());

            foreach (var key in server.Keys(pattern: $"stage3:user_lock:{EventId}:*"))
            {
                await db.KeyDeleteAsync(key);
            }

            await db.StringSetAsync(StockKey, 10);
            await dbContext.Orders.ExecuteDeleteAsync();

            return Results.Ok(new
            {
                message = "Redis 庫存已重置為 10 張，且 PostgreSQL 訂單表已清空"
            });
        })
        .WithSummary("1. 初始化 Stage 3 環境（Redis 10 張 + 清空 DB 訂單）");

        group.MapPost("/buy", async (
            string userId,
            IConnectionMultiplexer redis,
            IProducer<string, string> kafkaProducer,
            IConfiguration config) =>
        {
            if (string.IsNullOrWhiteSpace(userId))
                return Results.BadRequest(new { message = "請提供 userId" });

            var redisDb = redis.GetDatabase();
            var userLockKey = $"stage3:user_lock:{EventId}:{userId}";

            // 步驟 1：沿用 Stage 2 的原子 Lua 腳本扣庫存並鎖定使用者
            var remaining = (int)await redisDb.ScriptEvaluateAsync(
                Stage2RedisLuaEndpoints.ReserveLuaScript,
                keys: new RedisKey[] { StockKey, userLockKey },
                values: new RedisValue[] { 600 });

            if (remaining == -2)
                return Results.Conflict(new { userId, message = "重複搶購！每人限購 1 張" });
            if (remaining == -1)
                return Results.BadRequest(new { userId, message = "已售完" });

            // 步驟 2：產生唯一訂單編號（符合綠界 MerchantTradeNo 最長 20 碼英數字規範）
            var orderId = $"TK{DateTime.UtcNow:MMddHHmmss}{Random.Shared.Next(1000, 9999)}";
            var message = new OrderCreatedMessage(
                OrderId: orderId,
                UserId: userId,
                EventId: EventId,
                Quantity: 1,
                TotalAmount: 2800,
                CreatedAt: DateTimeOffset.UtcNow);

            // 步驟 3：將訂單訊息丟進 Kafka 佇列即刻返回，不直接寫入 PostgreSQL
            var topic = config["Kafka:OrderTopic"]!;
            await kafkaProducer.ProduceAsync(topic, new Message<string, string>
            {
                Key = orderId,
                Value = JsonSerializer.Serialize(message)
            });

            return Results.Accepted($"/stage3/orders/{orderId}", new
            {
                orderId,
                userId,
                status = "Queued",
                message = "搶票成功！訂單已進入 Kafka 排隊寫入資料庫"
            });
        })
        .WithSummary("2. 搶票並發送訂單至 Kafka");

        group.MapGet("/blast", async () =>
        {
            using var client = new HttpClient();
            var tasks = Enumerable.Range(1, 100)
                .Select(i => client.PostAsync($"http://localhost:5050/stage3/buy?userId=fan-{i:D3}", null));

            var responses = await Task.WhenAll(tasks);

            return Results.Ok(new
            {
                scenario = "100 人同時搶 10 張票 -> 寫入 Kafka 佇列",
                successQueued = responses.Count(r => r.IsSuccessStatusCode),
                rejected = responses.Count(r => !r.IsSuccessStatusCode),
                nextStep = "請呼叫 GET /stage3/orders 查看背景 Consumer 寫入 PostgreSQL 的訂單"
            });
        })
        .WithSummary("3. 模擬 100 人瞬間搶票並觀察 Kafka 削峰");

        group.MapGet("/orders", async (TicketDbContext dbContext) =>
        {
            var orders = await dbContext.Orders
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            return Results.Ok(new
            {
                totalOrdersInPostgres = orders.Count,
                orders
            });
        })
        .WithSummary("4. 查詢 PostgreSQL 中已建立的正式訂單");
    }
}
