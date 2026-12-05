using System.Reflection;
/// <summary>
/// 綠界全方位金流結帳請求模型（強型別 DTO）
/// </summary>
public class EcpayCheckoutRequest
{
    public string MerchantID { get; set; } = string.Empty;

    /*
    特店訂單編號均為唯一值，不可重複使用。
    英數字大小寫混合
    */
    public string MerchantTradeNo { get; set; } = string.Empty;

    // 格式為：yyyy/MM/dd HH:mm:ss
    public string MerchantTradeDate { get; set; } = string.Empty;

    // 此為固定值。
    public string PaymentType { get; set; } = "aio";

    /*
    請帶整數，不可有小數點。
    僅限新台幣
    */
    public int TotalAmount { get; set; }
    public string TradeDesc { get; set; } = string.Empty;

    // 如果商品名稱有多筆，需在金流選擇頁一行一行顯示商品名稱的話，商品名稱請以符號#分隔。
    public string ItemName { get; set; } = string.Empty;
    public string ReturnURL { get; set; } = string.Empty;

    /*
    Credit：信用卡
    ApplePay : Apple Pay
    WebATM：網路ATM
    ATM：自動櫃員機
    CVS：超商代碼
    BARCODE：超商條碼
    TWQR : 行動支付
    BNPL：無卡分期
    WeiXin：微信支付
    DigitalPayment : 電子支付 / 電子錢包
    */
    public string ChoosePayment { get; set; } = "Credit";


    /*
    當付款方式[ChoosePayment]為ALL時，可隱藏不需要的付款方式，多筆請以井號分隔 (#)。
    可用的參數值：

    Credit：信用卡
    ApplePay : Apple Pay
    WebATM：網路ATM
    ATM：自動櫃員機
    CVS：超商代碼
    BARCODE：超商條碼
    TWQR : 行動支付
    BNPL：無卡分期
    WeiXin：微信支付
    DigitalPayment : 電子支付 / 電子錢包
    */
    public string? IgnorePayment { get; set; }


    // 固定值，使用SHA256加密。
    public int EncryptType { get; set; } = 1;

    /*
    ReturnURL為付款結果通知回傳網址，為特店server或主機的URL，用來接收綠界後端回傳的付款結果通知。
    當消費者付款完成後，綠界會將付款結果參數以幕後回傳到該網址。詳細說明請參考付款結果通知

    請勿設定與Client端接收付款結果網址OrderResultURL相同位置，避免程式判斷錯誤。
    ReturnURL收到綠界後端回傳的付款結果通知後，請回應字串1|OK給綠界。
    1|OK僅是廠商回應綠界是否收到通知，並不會改變付款狀態。
    參數內容若有包含%26(&)及%3C(<) 這二個值時，請先進行urldecode() 避免呼叫API失敗。
    */

    // // 提供特店填入分店代號使用，僅可用英數字大小寫混合。
    // public string? StoreID { get; set; }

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
