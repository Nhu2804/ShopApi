using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface IRefreshTokenService
{
    Task<(string Token, DateTime ExpiresAt)> IssueAsync(int userId, CancellationToken ct);     // cấp refresh token (khi đăng nhập/đăng ký)
    Task<ServiceResult<AuthTokens>> RefreshAsync(string refreshToken, CancellationToken ct);   // đổi refresh token lấy cặp mới
    Task RevokeAsync(string refreshToken, CancellationToken ct);                               // thu hồi (đăng xuất)
}