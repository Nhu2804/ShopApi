namespace ShopApi.B2.Models;

// Các trạng thái của một đơn hàng
public enum OrderStatus
{
    Pending,    // vừa đặt, chờ xử lý
    Paid,       // đã thanh toán
    Shipped,    // đã giao cho vận chuyển
    Delivered,  // khách đã nhận hàng
    Cancelled   // đã hủy
}

// Một đơn hàng (1 đơn có nhiều dòng sản phẩm)
public class Order
{
    public int Id { get; set; }                                         // khóa chính
    public int UserId { get; set; }                             
    public DateTime CreatedAt { get; set; }  
    public DateTime? PaymentExpiresAt { get; set; }                     // null = COD hoặc đơn cũ không có hạn
    public OrderStatus Status { get; set; } = OrderStatus.Pending;      // mặc định là chờ xử lý
    public decimal TotalAmount { get; set; }                    
    public List<OrderItem> Items { get; set; } = new();                 // danh sách các dòng sản phẩm trong đơn
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.COD;
    public decimal ShippingFee { get; set; }                            

    // Địa chỉ giao hàng SAO CHÉP lúc đặt. Sau này người dùng sửa/xóa địa chỉ thì đơn cũ vẫn giữ nguyên
    public string ShipName { get; set; } = "";
    public string ShipPhone { get; set; } = "";
    public string ShipStreet { get; set; } = "";
    public string ShipWard { get; set; } = "";
    public string ShipDistrict { get; set; } = "";
    public string ShipCity { get; set; } = "";

    public string? TrackingCode { get; set; }                       // mã vận đơn (gán khi chuyển sang Shipped)
    public DateTime? ShippedAt { get; set; }                        // giờ giao cho vận chuyển (UTC)
    public DateTime? DeliveredAt { get; set; }                      // giờ khách nhận hàng (UTC)
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
}

// Một dòng trong đơn: "sản phẩm nào, mua bao nhiêu, giá bao nhiêu"
public class OrderItem
{
    public int Id { get; set; }

    public int OrderId { get; set; }                                // thuộc đơn nào (khóa ngoại)
    public Order? Order { get; set; }

    public int ProductId { get; set; }                              // mua sản phẩm nào (khóa ngoại)
    public Product? Product { get; set; }

    public int Quantity { get; set; }                               // số lượng mua

    // Lưu giá ngay lúc đặt hàng. Sau này sản phẩm đổi giá thì đơn cũ vẫn giữ giá cũ.
    public decimal UnitPrice { get; set; }
}

// Hình thức thanh toán
public enum PaymentMethod
{
    COD,
    VNPAY
}

public static class CancelReasons
{
    public const string Customer = "Khách hàng tự hủy";
    public const string Admin = "Cửa hàng hủy đơn";
    public const string PaymentExpired = "Quá hạn thanh toán VNPAY";
}