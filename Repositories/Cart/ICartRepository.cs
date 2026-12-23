using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public interface ICartRepository
{
    Task<List<CartItem>> GetByUserAsync(int userId, CancellationToken ct);          // kèm Product, để hiển thị
    Task<CartItem?> GetItemAsync(int userId, int productId, CancellationToken ct);  // có theo dõi, để sửa/xóa
    Task<int> CountItemsAsync(int userId, CancellationToken ct);
    Task<Product?> GetProductAsync(int productId, CancellationToken ct);

    Task AddAsync(CartItem item, CancellationToken ct);
    void Remove(CartItem item);
    Task ClearAsync(int userId, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}