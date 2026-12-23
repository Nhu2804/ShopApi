using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Data;
using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public class EfRefreshTokenRepository : IRefreshTokenRepository
{
    private readonly AppDbContext _db;
    public EfRefreshTokenRepository(AppDbContext db) => _db = db;

    public void Add(RefreshToken token) => _db.RefreshTokens.Add(token);

    // Không AsNoTracking vì có thể sẽ sửa RevokedAt nên EF phải theo dõi
    public Task<RefreshToken?> GetByHashAsync(string hash, CancellationToken ct)
        => _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

    public Task<User?> GetUserAsync(int userId, CancellationToken ct)
        => _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

    // UPDATE thẳng trong database, không cần nạp từng token lên rồi sửa
    public Task RevokeAllForUserAsync(int userId, DateTime now, CancellationToken ct)
        => _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);    // thu hồi token cũ + thêm token mới trong MỘT transaction
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;                      // token này vừa bị người khác thu hồi
        }
    }
}