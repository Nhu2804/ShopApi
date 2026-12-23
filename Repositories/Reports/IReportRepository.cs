using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public interface IReportRepository
{
    // Mỗi đơn được tính trong khoảng [fromUtc, toUtc): CreatedAt và tiền hàng (đã trừ phí ship)
    Task<List<OrderRevenueRow>> GetRevenueRowsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    // Mỗi dòng hàng của các đơn được tính trong khoảng [fromUtc, toUtc)
    Task<List<SoldItemRow>> GetSoldItemsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);
}