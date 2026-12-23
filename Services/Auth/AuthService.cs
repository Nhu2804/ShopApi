using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Data;
using ShopApi.B2.Models;
using ShopApi.B2.Constants;

namespace ShopApi.B2.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly ITokenService _tokens;
    private readonly IRefreshTokenService _refreshTokens;   

    public AuthService(AppDbContext db, ITokenService tokens, IRefreshTokenService refreshTokens)
    {
        _db = db;
        _tokens = tokens;
        _refreshTokens = refreshTokens;
    }

    public async Task<ServiceResult<AuthTokens>> RegisterAsync(RegisterRequest req, CancellationToken ct)
    {
        var email = req.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return ServiceResult<AuthTokens>.Fail(ResultStatus.Invalid, "Email không hợp lệ");
        if (req.Password is null || req.Password.Length < 8)
            return ServiceResult<AuthTokens>.Fail(ResultStatus.Invalid, "Mật khẩu tối thiểu 8 ký tự");

        // Email đã có là xung đột với dữ liệu hiện tại -> 409
        if (await _db.Users.AnyAsync(u => u.Email == email, ct))
            return ServiceResult<AuthTokens>.Fail(ResultStatus.Conflict, "Email đã được đăng ký");

        var user = new User
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            Role = UserRoles.User
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        return ServiceResult<AuthTokens>.Success(await IssueTokensAsync(user, ct));
    }

    public async Task<ServiceResult<AuthTokens>> LoginAsync(LoginRequest req, CancellationToken ct)
    {
        var email = req.Email?.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);

        // Cùng một thông báo cho "sai email" và "sai mật khẩu" để không lộ email nào tồn tại. Trả 401.
        if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return ServiceResult<AuthTokens>.Fail(ResultStatus.Unauthorized, "Email hoặc mật khẩu không đúng");

        return ServiceResult<AuthTokens>.Success(await IssueTokensAsync(user, ct));
    }

    // Cấp CẶP token cho một user (dùng chung cho đăng ký và đăng nhập)
    private async Task<AuthTokens> IssueTokensAsync(User user, CancellationToken ct)
    {
        // AuthResponse là record 2 thành phần: tách thẳng ra hai biến
        var (accessToken, accessExpires) = _tokens.CreateToken(user);
        var (refreshToken, refreshExpires) = await _refreshTokens.IssueAsync(user.Id, ct);

        return new AuthTokens(accessToken, accessExpires, refreshToken, refreshExpires);
    }
}