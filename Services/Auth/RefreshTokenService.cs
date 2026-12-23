using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using ShopApi.B2.Models;
using ShopApi.B2.Repositories;

namespace ShopApi.B2.Services;

public class RefreshTokenService : IRefreshTokenService
{
    private readonly IRefreshTokenRepository _repo;
    private readonly ITokenService _tokens;
    private readonly IConfiguration _config;
    private readonly ILogger<RefreshTokenService> _log;

    public RefreshTokenService(IRefreshTokenRepository repo, ITokenService tokens,
                               IConfiguration config, ILogger<RefreshTokenService> log)
    {
        _repo = repo;
        _tokens = tokens;
        _config = config;
        _log = log;
    }

    // Số ngày sống của refresh token: đọc từ appsettings, không có thì dùng 7
    private int RefreshDays => int.TryParse(_config["Jwt:RefreshTokenDays"], out var d) ? d : 7;

    // ===== CẤP refresh token mới (gọi khi đăng ký / đăng nhập thành công) =====
    public async Task<(string Token, DateTime ExpiresAt)> IssueAsync(int userId, CancellationToken ct)
    {
        var (plain, entity) = Create(userId);
        _repo.Add(entity);
        await _repo.SaveAsync(ct);
        return (plain, entity.ExpiresAt);     // trả bản GỐC cho client; trong DB chỉ có bản mã hóa
    }

    // ===== ĐỔI refresh token lấy cặp token mới =====
    public async Task<ServiceResult<AuthTokens>> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var stored = await _repo.GetByHashAsync(Hash(refreshToken), ct);

        // 1. Không có trong database: token giả hoặc gõ sai
        if (stored is null)
            return ServiceResult<AuthTokens>.Fail(ResultStatus.Unauthorized, "Refresh token không hợp lệ");

        // 2. Đã bị thu hồi mà vẫn được đem ra dùng: nghi bị đánh cắp -> thu hồi TẤT CẢ token của người này
        if (stored.RevokedAt is not null)
        {
            await _repo.RevokeAllForUserAsync(stored.UserId, now, ct);
            _log.LogWarning("Phát hiện dùng lại refresh token của user {UserId}, đã thu hồi toàn bộ", stored.UserId);
            return ServiceResult<AuthTokens>.Fail(ResultStatus.Unauthorized, "Refresh token đã bị thu hồi, vui lòng đăng nhập lại");
        }

        // 3. Hết hạn
        if (stored.ExpiresAt <= now)
            return ServiceResult<AuthTokens>.Fail(ResultStatus.Unauthorized, "Refresh token đã hết hạn, vui lòng đăng nhập lại");

        // 4. User còn tồn tại không
        var user = await _repo.GetUserAsync(stored.UserId, ct);
        if (user is null)
            return ServiceResult<AuthTokens>.Fail(ResultStatus.Unauthorized, "Tài khoản không còn tồn tại");

        // 5. XOAY VÒNG: thu hồi token cũ + tạo token mới, lưu cùng lúc (một transaction)
        var (plain, fresh) = Create(user.Id);
        stored.RevokedAt = now;
        _repo.Add(fresh);

        if (!await _repo.SaveAsync(ct))       // hai request cùng dùng một token: người đến sau thua
            return ServiceResult<AuthTokens>.Fail(ResultStatus.Unauthorized, "Refresh token đã được sử dụng");

        // 6. Cấp access token mới
        var (accessToken, accessExpires) = _tokens.CreateToken(user);
        return ServiceResult<AuthTokens>.Success(
            new AuthTokens(accessToken, accessExpires, plain, fresh.ExpiresAt));
    }

    // ===== THU HỒI (đăng xuất) =====
    public async Task RevokeAsync(string refreshToken, CancellationToken ct)
    {
        var stored = await _repo.GetByHashAsync(Hash(refreshToken), ct);
        if (stored is null || stored.RevokedAt is not null) return;    // không có hoặc đã thu hồi: coi như xong

        stored.RevokedAt = DateTime.UtcNow;
        await _repo.SaveAsync(ct);
    }

    // ===== Hàm phụ =====

    // Tạo token ngẫu nhiên (bản gốc) và bản ghi để lưu (chỉ chứa bản băm)
    private (string Plain, RefreshToken Entity) Create(int userId)
    {
        var plain = Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(64));   // 64 byte ngẫu nhiên an toàn
        var now = DateTime.UtcNow;
        var entity = new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(plain),
            CreatedAt = now,
            ExpiresAt = now.AddDays(RefreshDays)
        };
        return (plain, entity);
    }

    // SHA-256 rồi đổi sang chữ hex (64 ký tự)
    private static string Hash(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}