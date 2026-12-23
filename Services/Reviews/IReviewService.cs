using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface IReviewService
{
    Task<ServiceResult<ReviewResponse>> CreateAsync(int userId, int orderId, CreateReviewRequest req, CancellationToken ct);
    Task<ServiceResult<ReviewResponse>> UpdateAsync(int userId, int id, UpdateReviewRequest req, CancellationToken ct);
    Task<ServiceResult<bool>> DeleteMineAsync(int userId, int id, CancellationToken ct);
    Task<ServiceResult<bool>> DeleteAnyAsync(int id, CancellationToken ct);                       // Admin
    Task<ServiceResult<ProductReviewsResponse>> ListByProductAsync(int productId, int? page, int? size, CancellationToken ct);
    Task<ServiceResult<PagedResult<AdminReviewResponse>>> ListAllAsync(int? productId, int? rating, int? page, int? size, CancellationToken ct);
}