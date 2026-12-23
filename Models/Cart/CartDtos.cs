using System.ComponentModel.DataAnnotations;

namespace ShopApi.B2.Models;

public record AddCartItemRequest(
    [Range(1, int.MaxValue)] int ProductId,
    [Range(1, 99, ErrorMessage = "Số lượng từ 1 đến 99")] int Quantity);

public record UpdateCartItemRequest(
    [Range(1, 99, ErrorMessage = "Số lượng từ 1 đến 99")] int Quantity);

// UnitPrice là giá HIỆN TẠI của sản phẩm (giá chỉ được chốt khi đặt hàng)
public record CartItemResponse(
    int ProductId, string ProductName, decimal UnitPrice,
    int Quantity, decimal LineTotal, int Stock);

public record CartResponse(
    List<CartItemResponse> Items, int TotalQuantity, decimal TotalAmount);