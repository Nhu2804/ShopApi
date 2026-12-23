using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public interface IOrderRepository
{
    Task<List<Product>> GetProductsForUpdateAsync(List<int> ids, CancellationToken ct);   // CÓ theo dõi để trừ kho                                                                                       
    Task<Order?> CreateAsync(Order order, int? clearCartOfUserId, CancellationToken ct);    // clearCartOfUserId != null: xóa giỏ của người đó trong CÙNG transaction với việc tạo đơn
    Task<Order?> GetByIdAsync(int id, int userId, CancellationToken ct);                  // chỉ trả đơn của chính user
    Task<(List<Order> Items, int Total)> GetByUserAsync(int userId, int page, int size, CancellationToken ct);
    Task<(List<Order> Items, int Total)> GetAllAsync(int? userId, int page, int size, CancellationToken ct);  // tất cả đơn, có thể lọc theo người đặt
    Task<Order?> GetForUpdateAsync(int id, CancellationToken ct);   // lấy đơn CÓ theo dõi (kèm sản phẩm) để sửa
    Task<bool> SaveAsync(CancellationToken ct);                     // lưu thay đổi; false = có người sửa trước
    Task MarkSuccessfulPaymentsForRefundAsync(int orderId, CancellationToken ct);
    Task<List<int>> GetExpiredVnPayOrderIdsAsync(DateTime nowUtc, CancellationToken ct);
}