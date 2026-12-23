using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Data;
using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public class EfCartRepository : ICartRepository
{
    private readonly AppDbContext _db;
    public EfCartRepository(AppDbContext db) => _db = db;

    public Task<List<CartItem>> GetByUserAsync(int userId, CancellationToken ct) =>
        _db.CartItems.AsNoTracking()
            .Include(i => i.Product)                 // sản phẩm đã xóa mềm sẽ tự biến mất khỏi giỏ
            .Where(i => i.UserId == userId)          // luôn lọc theo chủ sở hữu
            .OrderBy(i => i.Id)
            .ToListAsync(ct);

    public Task<CartItem?> GetItemAsync(int userId, int productId, CancellationToken ct) =>
        _db.CartItems.FirstOrDefaultAsync(i => i.UserId == userId && i.ProductId == productId, ct);

    public Task<int> CountItemsAsync(int userId, CancellationToken ct) =>
        _db.CartItems.CountAsync(i => i.UserId == userId, ct);

    public Task<Product?> GetProductAsync(int productId, CancellationToken ct) =>
        _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, ct);

    public async Task AddAsync(CartItem item, CancellationToken ct) =>
        await _db.CartItems.AddAsync(item, ct);

    public void Remove(CartItem item) => _db.CartItems.Remove(item);

    // Xóa cả giỏ bằng 1 lệnh DELETE (không cần nạp từng dòng lên)
    public Task ClearAsync(int userId, CancellationToken ct) =>
        _db.CartItems.Where(i => i.UserId == userId).ExecuteDeleteAsync(ct);

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}