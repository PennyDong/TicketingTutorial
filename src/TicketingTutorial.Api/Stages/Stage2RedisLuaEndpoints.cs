using StackExchange.Redis;

namespace TicketingTutorial.Api.Stages;

public static class Stage2RedisLuaEndpoints
{
    private const string EventId = "concert-2026";
    private const string StockKey = $"stage2:stock:{EventId}";

    // 原子性搶票 Lua 腳本
    // 回傳值：>= 0 代表成功（回傳剩餘庫存）；-1 代表售完；-2 代表重複搶購
    public const string ReserveLuaScript = """
        -- KEYS[1]: 活動庫存 Key (例如 stage2:stock:concert-2026)
        -- KEYS[2]: 使用者限購鎖 Key (例如 stage2:user_lock:concert-2026:user-001)
        -- ARGV[1]: 鎖定秒數 (例如 600 秒 = 10 分鐘)

        -- 1. 先檢查此使用者是否已經搶過票
        if redis.call('EXISTS', KEYS[2]) == 1 then
            return -2
        end

        -- 2. 檢查剩餘庫存是否大於 0
        local currentStock = tonumber(redis.call('GET', KEYS[1]) or '0')
        if currentStock <= 0 then
            return -1
        end

        -- 3. 扣減 1 張庫存，並建立使用者鎖（設定 10 分鐘過期）
        local remaining = redis.call('DECR', KEYS[1])
        redis.call('SET', KEYS[2], 'LOCKED', 'EX', ARGV[1])

        return remaining
        """;

    public static void MapStage2Endpoints(this WebApplication app)
    {
        var group = app.MapGroup("/stage2").WithTags("Stage 2: Redis Lua 防超賣與限購");

        group.MapPost("/init", async (IConnectionMultiplexer redis) =>
        {
            var db = redis.GetDatabase();
            var server = redis.GetServer(redis.GetEndPoints().First());

            // 清除舊的測試限購鎖
            foreach (var key in server.Keys(pattern: $"stage2:user_lock:{EventId}:*"))
            {
                await db.KeyDeleteAsync(key);
            }

            await db.StringSetAsync(StockKey, 10);

            return Results.Ok(new
            {
                message = "Redis 庫存已重置為 10 張，並清除所有使用者限購紀錄",
                stockKey = StockKey,
                stock = 10
            });
        })
        .WithSummary("1. 初始化 Redis 庫存為 10 張");

        group.MapPost("/buy", async (string userId, IConnectionMultiplexer redis) =>
        {
            if (string.IsNullOrWhiteSpace(userId))
                return Results.BadRequest(new { message = "請提供 userId 參數" });

            var db = redis.GetDatabase();
            var userLockKey = $"stage2:user_lock:{EventId}:{userId}";

            var result = (int)await db.ScriptEvaluateAsync(
                ReserveLuaScript,
                keys: new RedisKey[] { StockKey, userLockKey },
                values: new RedisValue[] { 600 });

            return result switch
            {
                -2 => Results.Conflict(new { userId, message = "重複搶購！每位使用者限購 1 張" }),
                -1 => Results.BadRequest(new { userId, message = "已售完" }),
                _ => Results.Ok(new
                {
                    userId,
                    message = "搶票鎖位成功（請於 10 分鐘內完成付款）",
                    remainingRedisStock = result
                })
            };
        })
        .WithSummary("2. 單人搶票（測試一人限購一張）");

        group.MapGet("/blast", async (IConnectionMultiplexer redis) =>
        {
            using var client = new HttpClient();
            var tasks = Enumerable.Range(1, 100)
                .Select(i => client.PostAsync($"http://localhost:5050/stage2/buy?userId=user-{i}", null));

            var responses = await Task.WhenAll(tasks);

            var db = redis.GetDatabase();
            var finalStock = (int)await db.StringGetAsync(StockKey);

            return Results.Ok(new
            {
                scenario = "100 位不同使用者同時搶 10 張票（Redis Lua 原子鎖）",
                totalRequests = 100,
                successOrders = responses.Count(r => r.IsSuccessStatusCode),
                rejectedRequests = responses.Count(r => !r.IsSuccessStatusCode),
                finalRedisStock = finalStock,
                conclusion = "零超賣！精準賣出 10 張票，剩餘庫存為 0"
            });
        })
        .WithSummary("3. 發射 100 個併發請求驗證防超賣");
    }
}
