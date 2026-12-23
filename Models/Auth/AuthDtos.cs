using System.ComponentModel.DataAnnotations;

namespace ShopApi.B2.Models;

public record RegisterRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu từ 8 đến 100 ký tự")] string Password);

public record LoginRequest(
    [Required, StringLength(254)] string Email,
    [Required, StringLength(100)] string Password);

public record AuthResponse(string Token, DateTime ExpiresAt);