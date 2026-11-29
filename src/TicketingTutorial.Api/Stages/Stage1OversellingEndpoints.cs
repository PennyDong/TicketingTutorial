namespace TicketingTutorial.Api.Stages;

public static class Stage1OversellingEndpoints
{
    // 模擬資料庫中的商品庫存（初始 10 張票）
    private static int _fakeDbStock = 10;

    public static void MapStage1Endpoints(this WebApplication app)
    {
        var group = app.MapGroup("/stage1").WithTags("Stage 1: 傳統寫法超賣示範");

        group.MapPost("/init", () =>
        {
            _fakeDbStock = 10;
            return Results.Ok(new { message = "傳統 DB 庫存已重置為 10 張", stock = _fakeDbStock });
        })
        .WithSummary("1. 重置傳統 DB 庫存為 10 張");

        group.MapPost("/buy", async () =>
        {
            // 步驟 1：模擬 SELECT 查詢庫存
            if (_fakeDbStock <= 0)
            {
                return Results.BadRequest(new { message = "已售完" });
            }

            // 步驟 2：模擬資料庫 I/O 與網路傳輸延遲 15 毫秒（高併發破口就在這裡！）
            await Task.Delay(15);

            // 步驟 3：模擬執行 UPDATE Stock = Stock - 1
            _fakeDbStock--;

            return Results.Ok(new { message = "搶票成功", remainingDbStock = _fakeDbStock });
        })
        .WithSummary("2. 單次搶票（無鎖保護）");

        group.MapGet("/blast", async () =>
        {
            using var client = new HttpClient();
            var tasks = Enumerable.Range(1, 100)
                .Select(_ => client.PostAsync("http://localhost:5050/stage1/buy", null));

            var responses = await Task.WhenAll(tasks);

            return Results.Ok(new
            {
                scenario = "100 人同時搶 10 張票（傳統無鎖寫法）",
                totalRequests = 100,
                successOrders = responses.Count(r => r.IsSuccessStatusCode),
                rejectedRequests = responses.Count(r => !r.IsSuccessStatusCode),
                finalDbStock = _fakeDbStock,
                conclusion = _fakeDbStock < 0
                    ? $"發生嚴重超賣！多賣了 {Math.Abs(_fakeDbStock)} 張票！"
                    : "未超賣"
            });
        })
        .WithSummary("3. 發射 100 個併發請求測試超賣");
    }
}
