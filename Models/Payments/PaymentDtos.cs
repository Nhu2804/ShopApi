using System.ComponentModel.DataAnnotations;

namespace ShopApi.B2.Models;

public record CreatePaymentRequest(
    [Range(1, int.MaxValue, ErrorMessage = "OrderId là bắt buộc")] int OrderId);

// PaymentRequestUrl là dữ liệu yêu cầu thanh toán đã ký, gửi cho cổng giả (không phải trang để mở)
public record PaymentUrlResponse(string PaymentRequestUrl, string TxnRef, decimal Amount);

public record PaymentResultResponse(int OrderId, bool Success, string Message);
public record MyPaymentResponse(string TxnRef, decimal Amount, string Status, string Note, DateTime CreatedAt, DateTime? PaidAt);
public record PaymentTransactionResponse(
    int Id, int OrderId, string TxnRef, decimal Amount,
    string Status, string? GatewayResponseCode, DateTime CreatedAt, DateTime? PaidAt);