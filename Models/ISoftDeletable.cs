namespace ShopApi.B2.Models;

// Entity nào "xóa mềm" được thì implement interface này
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAt { get; set; }   // xóa lúc nào (UTC)
}