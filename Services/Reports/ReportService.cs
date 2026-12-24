using System.Globalization;
using ShopApi.B2.Models;
using ShopApi.B2.Repositories;

namespace ShopApi.B2.Services;

public class ReportService : IReportService
{
    private static readonly TimeSpan VnOffset = TimeSpan.FromHours(7);   // Việt Nam = UTC+7
    private const int MaxRangeDays = 731;     // tối đa khoảng 2 năm cho một lần xem
    private const int DefaultTop = 10;
    private const int MaxTop = 50;

    private readonly IReportRepository _repo;
    public ReportService(IReportRepository repo) => _repo = repo;

    // ===== DOANH THU THEO NGÀY / THÁNG =====
    public async Task<ServiceResult<RevenueReport>> GetRevenueAsync(DateOnly? from, DateOnly? to, string? groupBy, CancellationToken ct)
    {
        var mode = (groupBy ?? "day").Trim().ToLowerInvariant();
        if (mode != "day" && mode != "month")
            return ServiceResult<RevenueReport>.Fail(ResultStatus.Invalid, "groupBy chỉ nhận: day, month");

        var (fromDate, toDate) = ResolveRange(from, to);
        var error = ValidateRange(fromDate, toDate);
        if (error is not null)
            return ServiceResult<RevenueReport>.Fail(ResultStatus.Invalid, error);

        var (fromUtc, toUtc) = ToUtcRange(fromDate, toDate);
        var rows = await _repo.GetRevenueRowsAsync(fromUtc, toUtc, ct);

        // Gom theo ngày/tháng GIỜ VIỆT NAM: cộng 7 tiếng vào giờ UTC rồi lấy ngày
        var buckets = rows
            .GroupBy(r => Format(DateOnly.FromDateTime(r.RevenueAt + VnOffset), mode))
            .ToDictionary(g => g.Key, g => (Orders: g.Count(), Revenue: g.Sum(x => x.GoodsAmount)));

        // Liệt kê ĐỦ các kỳ trong khoảng; kỳ không có đơn thì là 0 (biểu đồ không bị đứt quãng)
        var points = new List<RevenuePoint>();
        foreach (var key in ListPeriods(fromDate, toDate, mode))
        {
            buckets.TryGetValue(key, out var b);
            points.Add(new RevenuePoint(key, b.Orders, Math.Round(b.Revenue, 2)));
        }

        var report = new RevenueReport(fromDate, toDate, mode,
            points.Sum(p => p.Orders), points.Sum(p => p.Revenue), points);
        return ServiceResult<RevenueReport>.Success(report);
    }

    // ===== SẢN PHẨM BÁN CHẠY =====
    public async Task<ServiceResult<TopProductsReport>> GetTopProductsAsync(DateOnly? from, DateOnly? to, int? top, CancellationToken ct)
    {
        var take = top ?? DefaultTop;
        if (take < 1 || take > MaxTop)
            return ServiceResult<TopProductsReport>.Fail(ResultStatus.Invalid, $"top phải từ 1 đến {MaxTop}");

        var (fromDate, toDate) = ResolveRange(from, to);
        var error = ValidateRange(fromDate, toDate);
        if (error is not null)
            return ServiceResult<TopProductsReport>.Fail(ResultStatus.Invalid, error);

        var (fromUtc, toUtc) = ToUtcRange(fromDate, toDate);
        var rows = await _repo.GetSoldItemsAsync(fromUtc, toUtc, ct);

        // Gom theo sản phẩm: bán nhiều nhất trước; bằng nhau thì doanh thu cao hơn trước
        var items = rows
            .GroupBy(r => r.ProductId)
            .Select(g => new TopProductItem(
                g.Key,
                g.First().ProductName,
                g.Sum(x => x.Quantity),
                Math.Round(g.Sum(x => x.UnitPrice * x.Quantity), 2)))
            .OrderByDescending(i => i.QuantitySold)
            .ThenByDescending(i => i.Revenue)
            .ThenBy(i => i.ProductId)
            .Take(take)
            .ToList();

        return ServiceResult<TopProductsReport>.Success(new TopProductsReport(fromDate, toDate, items));
    }

    // ----- Hàm phụ -----

    // Không truyền thì mặc định: 30 ngày gần nhất tính đến hôm nay (giờ Việt Nam)
    private static (DateOnly From, DateOnly To) ResolveRange(DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow + VnOffset);
        var toDate = to ?? today;
        var fromDate = from ?? toDate.AddDays(-29);
        return (fromDate, toDate);
    }

    private static string? ValidateRange(DateOnly from, DateOnly to)
    {
        if (from > to) return "from phải nhỏ hơn hoặc bằng to";
        if (to.DayNumber - from.DayNumber + 1 > MaxRangeDays) return $"Khoảng thời gian tối đa {MaxRangeDays} ngày";
        return null;
    }

    // Ngày Việt Nam [from, to] -> khoảng UTC [fromUtc, toUtc) để so với CreatedAt trong DB
    private static (DateTime FromUtc, DateTime ToUtc) ToUtcRange(DateOnly from, DateOnly to)
    {
        var fromUtc = DateTime.SpecifyKind(from.ToDateTime(TimeOnly.MinValue) - VnOffset, DateTimeKind.Utc);
        var toUtc = DateTime.SpecifyKind(to.AddDays(1).ToDateTime(TimeOnly.MinValue) - VnOffset, DateTimeKind.Utc);
        return (fromUtc, toUtc);
    }

    private static string Format(DateOnly d, string mode) =>
        d.ToString(mode == "day" ? "yyyy-MM-dd" : "yyyy-MM", CultureInfo.InvariantCulture);

    private static IEnumerable<string> ListPeriods(DateOnly from, DateOnly to, string mode)
    {
        if (mode == "day")
        {
            for (var d = from; d <= to; d = d.AddDays(1))
                yield return Format(d, mode);
        }
        else
        {
            // Tháng đầu và tháng cuối chỉ tính phần nằm trong khoảng from..to
            for (var d = new DateOnly(from.Year, from.Month, 1); d <= to; d = d.AddMonths(1))
                yield return Format(d, mode);
        }
    }
}