using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Data;
using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public class EfOrderRepository : IOrderRepository
{
    private readonly AppDbContext _db;
    public EfOrderRepository(AppDbContext db) => _db = db;

    // KHÔNG thêm IgnoreQueryFilters: đặt đơn mới thì sản phẩm đã xóa mềm phải bị coi là "không tồn tại"
    public Task<List<Product>> GetProductsForUpdateAsync(List<int> ids, CancellationToken ct)
        => _db.Products.Where(p => ids.Contains(p.Id)).ToListAsync(ct);

    public async Task<Order?> CreateAsync(Order order, int? clearCartOfUserId, CancellationToken ct)
    {
        try
        {
            _db.Orders.Add(order);

            // Đặt hàng từ giỏ: nạp các dòng giỏ rồi đánh dấu xóa, để chúng được lưu CÙNG lần SaveChanges
            // (nếu dùng ExecuteDeleteAsync thì nó chạy riêng, lỡ lỗi giữa chừng sẽ mất giỏ mà không có đơn)
            if (clearCartOfUserId is int uid)
            {
                var cartItems = await _db.CartItems.Where(i => i.UserId == uid).ToListAsync(ct);
                _db.CartItems.RemoveRange(cartItems);
            }

            await _db.SaveChangesAsync(ct);    // INSERT đơn + UPDATE Stock + DELETE giỏ: một transaction
            return order;
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;                        // có người đã đổi Stock trước
        }
    }

    // IgnoreQueryFilters: đơn cũ vẫn thấy cả sản phẩm đã xóa mềm
    public Task<Order?> GetByIdAsync(int id, int userId, CancellationToken ct)
        => _db.Orders.IgnoreQueryFilters().AsNoTracking()
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId, ct);

    public async Task<(List<Order> Items, int Total)> GetByUserAsync(int userId, int page, int size, CancellationToken ct)
    {
        var query = _db.Orders.IgnoreQueryFilters().AsNoTracking().Where(o => o.UserId == userId);

        var total = await query.CountAsync(ct);

        var items = await query
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<(List<Order> Items, int Total)> GetAllAsync(int? userId, int page, int size, CancellationToken ct)
    {
        var query = _db.Orders.IgnoreQueryFilters().AsNoTracking().AsQueryable();

        if (userId is not null)
            query = query.Where(o => o.UserId == userId.Value);

        var total = await query.CountAsync(ct);

        var items = await query
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return (items, total);
    }

    // IgnoreQueryFilters: hủy đơn vẫn hoàn kho được cho sản phẩm đã xóa mềm
    public Task<Order?> GetForUpdateAsync(int id, CancellationToken ct)
        => _db.Orders.IgnoreQueryFilters()
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    // Đơn đã thanh toán online bị hủy: đánh dấu giao dịch thành công là "cần hoàn tiền".
    // Chỉ đổi trạng thái trong DbContext, được lưu CÙNG lần SaveAsync với việc hủy đơn (một transaction)
    public async Task MarkSuccessfulPaymentsForRefundAsync(int orderId, CancellationToken ct)
    {
        var payments = await _db.PaymentTransactions
            .Where(t => t.OrderId == orderId && t.Status == PaymentTransactionStatus.Success)
            .ToListAsync(ct);

        foreach (var p in payments)
            p.Status = PaymentTransactionStatus.NeedsRefund;
    }

    public Task<List<int>> GetExpiredVnPayOrderIdsAsync(DateTime nowUtc, CancellationToken ct)
    => _db.Orders.AsNoTracking()
        .Where(o => o.PaymentMethod == PaymentMethod.VNPAY
                 && o.Status == OrderStatus.Pending
                 && o.PaymentExpiresAt != null
                 && o.PaymentExpiresAt <= nowUtc)
        .OrderBy(o => o.PaymentExpiresAt).ThenBy(o => o.Id)
        .Select(o => o.Id)
        .Take(100)
        .ToListAsync(ct);
}