namespace ShopApi.B2.Models;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";   // KHÔNG BAO GIỜ lưu mật khẩu gốc
    public string Role { get; set; } = string.Empty;
}