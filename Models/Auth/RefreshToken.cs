namespace ShopApi.B2.Models;

// Một refresh token đã cấp, lưu trong database
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }                 // token này của ai
    public string TokenHash { get; set; } = "";     // hash của token, không lưu token gốc
    public DateTime CreatedAt { get; set; }         // cấp lúc nào
    public DateTime ExpiresAt { get; set; }         // hết hạn lúc nào
    public DateTime? RevokedAt { get; set; }        // null = còn hiệu lực; có giá trị = đã bị thu hồi lúc đó
}