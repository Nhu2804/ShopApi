using System.ComponentModel.DataAnnotations;

namespace ShopApi.B2.Models;

// Client gửi lên khi refresh hoặc logout
public record RefreshRequest(
    [Required(ErrorMessage = "refreshToken is required")] string RefreshToken);

// Server trả về sau khi đăng ký, đăng nhập hoặc refresh: cả hai token
public record AuthTokens(
    string AccessToken,                 // dùng gọi API
    DateTime AccessTokenExpires,
    string RefreshToken,                // dùng xin access token mới khi hết hạn
    DateTime RefreshTokenExpires);

