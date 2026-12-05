namespace TicketingTutorial.Api.Contracts;

/// <summary>
/// Kafka 訂單建立事件（前後台共用的訊息契約）
/// </summary>
public record OrderCreatedMessage(
    string OrderId,
    string UserId,
    string EventId,
    int Quantity,
    int TotalAmount,
    DateTimeOffset CreatedAt);
