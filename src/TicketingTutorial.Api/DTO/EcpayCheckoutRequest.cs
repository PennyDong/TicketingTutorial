/// <summary>
/// 綠界全方位金流結帳請求模型（強型別 DTO）
/// </summary>
public class EcpayCheckoutRequest
{
    public string MerchantID { get; set; } = string.Empty;
    public string MerchantTradeNo { get; set; } = string.Empty;
    public string MerchantTradeDate { get; set; } = string.Empty;
    public string PaymentType { get; set; } = "aio";
    public int TotalAmount { get; set; }
    public string TradeDesc { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string ReturnURL { get; set; } = string.Empty;
    public string ChoosePayment { get; set; } = "Credit";
    public int EncryptType { get; set; } = 1;

    // 選填欄位：只有賦值時才會被放進表單與簽章計算
    public string? ClientBackURL { get; set; }
    public string? OrderResultURL { get; set; }

    /// <summary>
    /// 自動將非 null 的屬性轉為 Dictionary，供計算 CheckMacValue 與產生 HTML Form 使用
    /// </summary>
    public Dictionary<string, string> ToDictionary()
    {
        return GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(prop => new { prop.Name, Value = prop.GetValue(this)?.ToString() })
            .Where(x => !string.IsNullOrEmpty(x.Value))
            .ToDictionary(x => x.Name, x => x.Value!);
    }
}
