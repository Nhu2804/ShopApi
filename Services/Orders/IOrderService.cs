using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface IOrderService
{
    Task<ServiceResult<OrderResponse>> CreateAsync(int userId, CreateOrderRequest req, CancellationToken ct);
    Task<ServiceResult<OrderResponse>> GetByIdAsync(int userId, int id, CancellationToken ct);
    Task<PagedResult<OrderResponse>> GetMineAsync(int userId, int? page, int? size, CancellationToken ct);
    Task<PagedResult<OrderResponse>> GetAllAsync(int? userId, int? page, int? size, CancellationToken ct);
    Task<ServiceResult<OrderResponse>> UpdateStatusAsync(int id, UpdateOrderStatusRequest req, CancellationToken ct);
    Task<ServiceResult<OrderResponse>> CheckoutAsync(int userId, CheckoutRequest req, CancellationToken ct);
    Task<ServiceResult<OrderResponse>> CancelMineAsync(int userId, int id, CancellationToken ct);
    Task<bool> ExpirePendingVnPayOrderAsync(int orderId, DateTime nowUtc, CancellationToken ct);
}