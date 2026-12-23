using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public interface IReviewRepository
{
    Task<Order?> GetOrderWithItemsAsync(int orderId, CancellationToken ct);              // chỉ đọc
    Task<string?> GetProductNameAsync(int productId, CancellationToken ct);   // null = sản phẩm không có hoặc đã xóa
    Task<bool> ProductExistsAsync(int productId, CancellationToken ct);                  // sản phẩm xóa mềm = không tồn tại
    Task<bool> ExistsForOrderItemAsync(int orderItemId, CancellationToken ct);
    Task<bool> AddAsync(Review review, CancellationToken ct);                            // false = trùng (đã có đánh giá)
    Task<ReviewRow?> GetRowByIdAsync(int id, CancellationToken ct);
    Task<(List<ReviewRow> Items, int Total)> GetByProductAsync(int productId, int page, int size, CancellationToken ct);
    Task<List<RatingCountRow>> GetRatingCountsAsync(List<int> productIds, CancellationToken ct);
    Task<(List<AdminReviewResponse> Items, int Total)> GetAllAsync(int? productId, int? rating, int page, int size, CancellationToken ct);
    Task<Review?> GetForUpdateAsync(int id, CancellationToken ct);                       // CÓ theo dõi
    void Remove(Review review);
    Task SaveAsync(CancellationToken ct);
}