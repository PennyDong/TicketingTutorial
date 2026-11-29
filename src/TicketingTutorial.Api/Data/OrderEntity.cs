using System.ComponentModel.DataAnnotations;

namespace TicketingTutorial.Api.Data;

public class OrderEntity
{
    [Key]
    [MaxLength(32)]
    public string OrderId { get; set; } = string.Empty;

    [MaxLength(64)]
    public string UserId { get; set; } = string.Empty;

    [MaxLength(64)]
    public string EventId { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public int TotalAmount { get; set; }

    /// <summary>
    /// 訂單狀態：PendingPayment（待付款）、Paid（已付款）、Cancelled（已取消）
    /// </summary>
    [MaxLength(32)]
    public string Status { get; set; } = "PendingPayment";

    /// <summary>
    /// 綠界交易編號（付款成功回調時寫入）
    /// </summary>
    [MaxLength(64)]
    public string? EcpayTradeNo { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? PaidAt { get; set; }
}
