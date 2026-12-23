namespace ShopApi.B2.Models;

// Một đánh giá cho MỘT dòng sản phẩm trong MỘT đơn đã giao.
public class Review
{
    public int Id { get; set; }
    public int ProductId { get; set; }      
    public int UserId { get; set; }        
    public int OrderItemId { get; set; }     // dòng đơn hàng được đánh giá ( mỗi lần mua = một đánh giá)
    public int Rating { get; set; }          // 1 đến 5
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}