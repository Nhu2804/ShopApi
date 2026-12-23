using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public interface ICategoryRepository
{
    Task<List<Category>> GetAllAsync(CancellationToken ct);
    Task<bool> ExistsAsync(int id, CancellationToken ct);

    Task<Category?> GetByIdAsync(int id, CancellationToken ct);        // có theo dõi, dùng để sửa/xóa
    Task<bool> NameExistsAsync(string name, int? excludeId, CancellationToken ct);
    Task<bool> HasProductsAsync(int id, CancellationToken ct);

    Task AddAsync(Category category, CancellationToken ct);
    void Remove(Category category);
    Task SaveAsync(CancellationToken ct);
}