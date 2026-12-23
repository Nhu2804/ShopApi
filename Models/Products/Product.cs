namespace ShopApi.B2.Models;

// Entity: EF theo dõi và sửa từng property, nên dùng class có setter
// (record bất biến với "with" không hợp để EF cập nhật)
public class Product : ISoftDeletable
{
    public int Id { get; set; }                 // khóa chính (EF tự nhận tên "Id")
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }

    public int CategoryId { get; set; }         // khóa ngoại
    public Category? Category { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
}