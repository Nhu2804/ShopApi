using System.ComponentModel.DataAnnotations;

namespace ShopApi.B2.Models;

// ----- Dữ liệu client GỬI LÊN -----
public record OrderItemRequest(int ProductId, int Quantity);

public record CreateOrderRequest(
    List<OrderItemRequest> Items,
    [Range(1, int.MaxValue, ErrorMessage = "AddressId là bắt buộc")] int AddressId,
    string? PaymentMethod = null);   // "COD" hoặc "VNPAY"; bỏ trống = COD

public record CheckoutRequest(
    [Range(1, int.MaxValue, ErrorMessage = "AddressId là bắt buộc")] int AddressId,
    string? PaymentMethod = null);

public record UpdateOrderStatusRequest(
    [Required(ErrorMessage = "Status là bắt buộc")]
    string Status);

// ----- Dữ liệu API TRẢ VỀ -----
public record OrderItemResponse(int ProductId, string? ProductName, int Quantity, decimal UnitPrice);

public record ShippingAddressResponse(
    string RecipientName, string Phone, string Street, string Ward, string District, string City);

// TotalAmount = tiền hàng + ShippingFee
public record OrderResponse(
    int Id, DateTime CreatedAt, string Status, string PaymentMethod,
    decimal ShippingFee, decimal TotalAmount,
    string? TrackingCode, DateTime? ShippedAt, DateTime? DeliveredAt,
    ShippingAddressResponse ShippingAddress,
    List<OrderItemResponse> Items,
    DateTime? PaymentExpiresAt = null,      // hạn thanh toán (chỉ đơn VNPAY mới có)
    DateTime? CancelledAt = null,
    string? CancelReason = null);