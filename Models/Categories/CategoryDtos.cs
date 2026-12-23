using System.ComponentModel.DataAnnotations;

namespace ShopApi.B2.Models;

// Dùng cho cả thêm và sửa. Required cũng chặn tên chỉ toàn khoảng trắng
public record CategoryRequest(
    [Required, StringLength(100)] string Name);