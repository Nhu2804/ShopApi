namespace ShopApi.B2.Models;

// Một món trong giỏ của một người dùng
public class CartItem
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;   // để lấy tên, giá hiện tại
    public int Quantity { get; set; }
}