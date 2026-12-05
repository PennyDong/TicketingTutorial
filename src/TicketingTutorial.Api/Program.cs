using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using TicketingTutorial.Api.Data;
using TicketingTutorial.Api.Stages;
using TicketingTutorial.Api.Workers;

//
var builder = WebApplication.CreateBuilder(args);

// 1. 註冊 Swagger 服務
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "高併發購票系統（Stage 1 ~ Stage 3）",
        Version = "v1"
    });
});

// 2. 註冊 Redis 單例連線（若 appsettings.json 尚未設定則預設連本機 6379）
var redisConnStr = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379,abortConnect=false";
builder.Services.AddSingleton<IConnectionMultiplexer>(
    _ => ConnectionMultiplexer.Connect(redisConnStr));

// 3. 註冊 Kafka Producer 單例（具備內部批次緩衝與執行緒安全）
var kafkaBootstrap = builder.Configuration["Kafka:BootstrapServers"] ?? "localhost:9094";
builder.Services.AddSingleton<IProducer<string, string>>(_ =>
    new ProducerBuilder<string, string>(new ProducerConfig
    {
        BootstrapServers = kafkaBootstrap,
        Acks = Acks.All
    }).Build());

// 4. 註冊 PostgreSQL EF Core（使用你已建立的 TicketDbContext）
var postgresConnStr = builder.Configuration.GetConnectionString("Postgres")!;
builder.Services.AddDbContext<TicketDbContext>(
    options => options.UseNpgsql(postgresConnStr));

// 5. 註冊 Stage 3 的 Kafka 背景消費者
builder.Services.AddHostedService<OrderConsumerWorker>();

var app = builder.Build();

// 自動在 PostgreSQL 建立 Orders 資料表
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TicketDbContext>();
    await db.Database.EnsureCreatedAsync();
}

// 3. 啟用 Swagger 網頁介面
app.UseSwagger();
app.UseSwaggerUI();

// 4. 掛載
app.MapStage1Endpoints();
app.MapStage2Endpoints();
app.MapStage3Endpoints();
// 開啟根目錄時自動導向 Swagger
app.MapGet("/", () => Results.Redirect("/swagger"));

app.Run("http://localhost:5050");
