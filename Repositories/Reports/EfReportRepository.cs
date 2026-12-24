using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Data;
using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public class EfReportRepository : IReportRepository
{
    private readonly AppDbContext _db;
    public EfReportRepository(AppDbContext db) => _db = db;

    // Chỗ DUY NHẤT quyết định "đơn nào được tính doanh thu" = đơn đã THU ĐƯỢC TIỀN:
    //  - VNPAY: tiền vào từ khi cổng xác nhận (Paid, Shipped, Delivered)
    //  - COD: tiền mặt chỉ thu khi giao thành công (Delivered)
    // IgnoreQueryFilters: sản phẩm đã xóa mềm vẫn được tính trong thống kê
    private IQueryable<Order> CountedOrders(DateTime fromUtc, DateTime toUtc)
    {
        return
            from o in _db.Orders.IgnoreQueryFilters().AsNoTracking()

                // Chỉ lấy đơn đã thu được tiền
            where
                (o.PaymentMethod == PaymentMethod.COD && o.Status == OrderStatus.Delivered)
                ||
                (o.PaymentMethod == PaymentMethod.VNPAY
                    && (o.Status == OrderStatus.Paid || o.Status == OrderStatus.Shipped || o.Status == OrderStatus.Delivered))

            // Ngày ghi nhận doanh thu: COD = ngày giao, VNPAY = ngày thanh toán (thiếu thì lấy ngày đặt)
            let revenueAt = o.PaymentMethod == PaymentMethod.COD
                ? (o.DeliveredAt ?? o.CreatedAt)
                : (_db.PaymentTransactions
                      .Where(t => t.OrderId == o.Id && t.Status == PaymentTransactionStatus.Success)
                      .Min(t => t.PaidAt) ?? o.CreatedAt)

            // Lọc theo khoảng thời gian
            where revenueAt >= fromUtc && revenueAt < toUtc

            select o;
    }

    public async Task<List<OrderRevenueRow>> GetRevenueRowsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var rows = await CountedOrders(fromUtc, toUtc)
            .Select(o => new
            {
                // PHẢI giống hệt biểu thức revenueAt ở trên
                RevenueAt = o.PaymentMethod == PaymentMethod.COD
                    ? (o.DeliveredAt ?? o.CreatedAt)
                    : (_db.PaymentTransactions
                          .Where(t => t.OrderId == o.Id && t.Status == PaymentTransactionStatus.Success)
                          .Min(t => t.PaidAt) ?? o.CreatedAt),
                o.TotalAmount,
                o.ShippingFee
            })
            .ToListAsync(ct);

        return rows.Select(r => new OrderRevenueRow(r.RevenueAt, r.TotalAmount - r.ShippingFee)).ToList();
    }

    public async Task<List<SoldItemRow>> GetSoldItemsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var rows = await CountedOrders(fromUtc, toUtc)
            .SelectMany(o => o.Items)
            .Select(i => new { i.ProductId, ProductName = i.Product!.Name, i.Quantity, i.UnitPrice })
            .ToListAsync(ct);

        return rows.Select(r => new SoldItemRow(r.ProductId, r.ProductName, r.Quantity, r.UnitPrice)).ToList();
    }
}