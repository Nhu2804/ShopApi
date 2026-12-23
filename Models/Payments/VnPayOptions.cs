namespace ShopApi.B2.Models;

// Cấu hình đọc từ mục "Payment:VnPay" (khóa để trong User Secrets)
public class VnPayOptions
{
    public string HashSecret { get; set; } = "";
}