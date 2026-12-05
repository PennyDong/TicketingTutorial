using StackExchange.Redis;
using TicketingTutorial.Api.Stages;

var builder = WebApplication.CreateBuilder(args);

// 1. 註冊 Swagger 服務
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "高併發購票系統（Stage 1 & Stage 2 測試版）",
        Version = "v1"
    });
});

// 2. 註冊 Redis 單例連線（若 appsettings.json 尚未設定則預設連本機 6379）
var redisConnStr = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379,abortConnect=false";
builder.Services.AddSingleton<IConnectionMultiplexer>(
    _ => ConnectionMultiplexer.Connect(redisConnStr));

var app = builder.Build();

// 3. 啟用 Swagger 網頁介面
app.UseSwagger();
app.UseSwaggerUI();

// 4. 只掛載目前已建立的 Stage 1 與 Stage 2 端點
app.MapStage1Endpoints();
app.MapStage2Endpoints();

// 開啟根目錄時自動導向 Swagger
app.MapGet("/", () => Results.Redirect("/swagger"));

app.Run("http://localhost:5050");
