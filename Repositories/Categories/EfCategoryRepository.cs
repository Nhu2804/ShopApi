using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Data;
using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public class EfCategoryRepository : ICategoryRepository
{
    private readonly AppDbContext _db;
    public EfCategoryRepository(AppDbContext db) => _db = db;

    public Task<List<Category>> GetAllAsync(CancellationToken ct)
        => _db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct);

    public Task<bool> ExistsAsync(int id, CancellationToken ct)
        => _db.Categories.AnyAsync(c => c.Id == id, ct);   // SELECT EXISTS(...)

    // KHÔNG AsNoTracking: EF phải theo dõi để biết đã sửa/xóa gì
    public Task<Category?> GetByIdAsync(int id, CancellationToken ct)
        => _db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);

    // Trùng tên không phân biệt hoa thường; excludeId để lúc sửa không tự trùng chính mình
    public Task<bool> NameExistsAsync(string name, int? excludeId, CancellationToken ct)
    {
        var n = name.ToLower();
        return _db.Categories.AnyAsync(c => c.Name.ToLower() == n && c.Id != (excludeId ?? 0), ct);
    }

    // Bộ lọc xóa mềm tự bỏ qua sản phẩm đã xóa: danh mục chỉ còn sản phẩm đã xóa vẫn xóa được
    public Task<bool> HasProductsAsync(int id, CancellationToken ct)
        => _db.Products.AnyAsync(p => p.CategoryId == id, ct);

    public async Task AddAsync(Category category, CancellationToken ct)
        => await _db.Categories.AddAsync(category, ct);

    public void Remove(Category category) => _db.Categories.Remove(category);   // thành xóa mềm nhờ SaveChanges

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}