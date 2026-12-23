using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface IReportService
{
    Task<ServiceResult<RevenueReport>> GetRevenueAsync(DateOnly? from, DateOnly? to, string? groupBy, CancellationToken ct);
    Task<ServiceResult<TopProductsReport>> GetTopProductsAsync(DateOnly? from, DateOnly? to, int? top, CancellationToken ct);
}