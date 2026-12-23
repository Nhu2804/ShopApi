using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public interface IRefreshTokenRepository
{
    void Add(RefreshToken token);                                                // đánh dấu cần thêm (chưa lưu)
    Task<RefreshToken?> GetByHashAsync(string hash, CancellationToken ct);       // tìm theo hash, CÓ theo dõi để sửa
    Task<User?> GetUserAsync(int userId, CancellationToken ct);                  // lấy user để cấp access token
    Task RevokeAllForUserAsync(int userId, DateTime now, CancellationToken ct);  // thu hồi mọi token còn hiệu lực của user
    Task<bool> SaveAsync(CancellationToken ct);                                  // false = xung đột (có người sửa trước)
}