namespace ShopApi.B2.Models;

// Hứng mục "Paging" trong appsettings.json (tên phải khớp)
public class PagingOptions
{
    public int DefaultSize { get; set; } = 10;
    public int MaxSize { get; set; } = 100;
}