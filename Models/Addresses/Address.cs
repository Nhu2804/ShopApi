namespace ShopApi.B2.Models;

// Một địa chỉ giao hàng. Một User có NHIỀU Address (quan hệ một-nhiều)
public class Address
{
    public int Id { get; set; }
    public int UserId { get; set; }                 // địa chỉ này của ai (khóa ngoại tới User)
    public string RecipientName { get; set; } = ""; // tên người nhận
    public string Phone { get; set; } = "";
    public string Street { get; set; } = "";        // số nhà, tên đường
    public string Ward { get; set; } = "";          // phường/xã
    public string District { get; set; } = "";      // quận/huyện
    public string City { get; set; } = "";          // tỉnh/thành
    public bool IsDefault { get; set; }             // địa chỉ mặc định
}