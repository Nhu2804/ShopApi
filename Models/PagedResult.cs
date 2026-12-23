namespace ShopApi.B2.Models;

// Kiểu kết quả phân trang dùng chung cho mọi danh sách. T là kiểu của từng phần tử (ProductResponse, OrderResponse...)
public record PagedResult<T>(List<T> Items, int Page, int Size, int TotalItems)
{
    // Các trường tính từ các trường trên, tự xuất hiện trong JSON
    public int TotalPages => Size <= 0 ? 0 : (int)Math.Ceiling((double)TotalItems / Size);  // làm tròn LÊN: 37 mục, size 10 → 4 trang
    public bool HasNext => Page < TotalPages;
    public bool HasPrevious => Page > 1;
}

// Chuẩn hóa page/size do client gửi, dùng chung cho Product và Order
public static class PagingHelper
{
    public static (int Page, int Size) Normalize(int? page, int? size, PagingOptions options)
    {
        var max = Math.Max(options.MaxSize, 1);                           // size tối đa (từ appsettings), ít nhất 1
        var defaultSize = Math.Clamp(options.DefaultSize, 1, max);        // size mặc định, nằm trong [1, max]

        var p = Math.Clamp(page ?? 1, 1, 1_000_000);                      // page từ 1 đến 1 triệu (chặn tràn số)
        var s = Math.Clamp(size ?? defaultSize, 1, max);                  // không gửi size thì dùng mặc định
        return (p, s);
    }
}