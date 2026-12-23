namespace ShopApi.B2.Models;

// ----- Dữ liệu API TRẢ VỀ -----
// Một kỳ (một ngày hoặc một tháng)
public record RevenuePoint(string Period, int Orders, decimal Revenue);

public record RevenueReport(
    DateOnly From, DateOnly To, string GroupBy,
    int TotalOrders, decimal TotalRevenue, List<RevenuePoint> Points);

public record TopProductItem(int ProductId, string ProductName, int QuantitySold, decimal Revenue);

public record TopProductsReport(DateOnly From, DateOnly To, List<TopProductItem> Items);

// ----- Dòng dữ liệu thô lấy từ database (dùng nội bộ giữa repository và service) -----
public record OrderRevenueRow(DateTime CreatedAt, decimal GoodsAmount);                       // tiền hàng của 1 đơn
public record SoldItemRow(int ProductId, string ProductName, int Quantity, decimal UnitPrice); // 1 dòng hàng đã bán