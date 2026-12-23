using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface ICartService
{
    Task<CartResponse> GetAsync(int userId, CancellationToken ct);
    Task<ServiceResult<CartResponse>> AddItemAsync(int userId, AddCartItemRequest req, CancellationToken ct);
    Task<ServiceResult<CartResponse>> UpdateItemAsync(int userId, int productId, UpdateCartItemRequest req, CancellationToken ct);
    Task<ServiceResult<bool>> RemoveItemAsync(int userId, int productId, CancellationToken ct);
    Task ClearAsync(int userId, CancellationToken ct);
}