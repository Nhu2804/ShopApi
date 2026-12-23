using System.ComponentModel.DataAnnotations;

namespace ShopApi.B2.Models;

// Dùng chung cho tạo mới và sửa. Attribute kiểm tra "hình dạng" dữ liệu
public record AddressRequest(
    [Required, StringLength(100)] string RecipientName,
    [Required, RegularExpression(@"^0\d{9,10}$", ErrorMessage = "Số điện thoại không hợp lệ")] string Phone,
    [Required, StringLength(200)] string Street,
    [Required, StringLength(100)] string Ward,
    [Required, StringLength(100)] string District,
    [Required, StringLength(100)] string City,
    bool IsDefault = false);

public record AddressResponse(
    int Id, string RecipientName, string Phone,
    string Street, string Ward, string District, string City, bool IsDefault);