using System.ComponentModel.DataAnnotations;

namespace ShopApi.B2.Models;

// DTO vào: không có Id (server cấp / Id nằm trên route)
// Các attribute bên dưới là luật kiểm tra hình dạng dữ liệu, framework tự kiểm tra trước khi vào endpoint
public record CreateProductRequest(
    [Required(ErrorMessage = "Name là bắt buộc")]
    [StringLength(200, MinimumLength = 1, ErrorMessage = "Name tối đa 200 ký tự")]
    string Name,

    [Range(typeof(decimal), "0.01", "1000000000", ErrorMessage = "Price phải lớn hơn 0")]
    decimal Price,

    [Range(1, int.MaxValue, ErrorMessage = "CategoryId không hợp lệ")]
    int CategoryId,

    [Range(0, 1000000, ErrorMessage = "Stock phải từ 0 đến 1.000.000")]
    int Stock);

public record UpdateProductRequest(
    [Required(ErrorMessage = "Name là bắt buộc")]
    [StringLength(200, MinimumLength = 1, ErrorMessage = "Name tối đa 200 ký tự")]
    string Name,

    [Range(typeof(decimal), "0.01", "1000000000", ErrorMessage = "Price phải lớn hơn 0")]
    decimal Price,

    [Range(1, int.MaxValue, ErrorMessage = "CategoryId không hợp lệ")]
    int CategoryId,

    [Range(0, 1000000, ErrorMessage = "Stock phải từ 0 đến 1.000.000")]
    int Stock);

// DTO ra: tách khỏi Product để không lộ trường nội bộ (thêm Stock)
public record ProductResponse(int Id, string Name, decimal Price, int Stock, int CategoryId, string? CategoryName, double? AverageRating = null, int ReviewCount = 0);
public record CategoryResponse(int Id, string Name);