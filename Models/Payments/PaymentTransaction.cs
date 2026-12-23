namespace ShopApi.B2.Models;

public enum PaymentTransactionStatus
{
    Pending,    // vừa tạo, chưa thanh toán
    Success,    // đã thanh toán thành công
    Failed,      // thanh toán thất bại
    NeedsRefund  // đã thanh toán nhưng cần hoàn tiền (do hủy đơn)
}

// Một lần thanh toán của một đơn. Một đơn có thể có nhiều giao dịch (thất bại rồi thử lại)
public class PaymentTransaction
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string TxnRef { get; set; } = "";          // mã giao dịch gửi sang cổng (duy nhất)
    public decimal Amount { get; set; }                // số tiền khách phải trả (= tổng đơn)
    public PaymentTransactionStatus Status { get; set; } = PaymentTransactionStatus.Pending;
    public string? GatewayResponseCode { get; set; }   // mã cổng trả về ("00" = thành công)
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
}