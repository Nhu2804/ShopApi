namespace ShopApi.B2.Models;

public class OrderExpirationOptions
{
    public int VnPayTimeoutMinutes { get; set; } = 0;     // 0 = không đặt hạn cho đơn mới
    public int ScanIntervalSeconds { get; set; } = 30;    // bao lâu quét một lần
}