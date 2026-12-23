namespace ShopApi.B2.Models;

public class Category : ISoftDeletable
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    // Phía "1": một danh mục có nhiều sản phẩm
    public List<Product> Products { get; set; } = new();
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
}