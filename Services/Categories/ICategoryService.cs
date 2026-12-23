using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface ICategoryService
{
    Task<List<CategoryResponse>> GetAllAsync(CancellationToken ct);
    Task<ServiceResult<CategoryResponse>> GetByIdAsync(int id, CancellationToken ct);
    Task<ServiceResult<CategoryResponse>> CreateAsync(CategoryRequest req, CancellationToken ct);
    Task<ServiceResult<CategoryResponse>> UpdateAsync(int id, CategoryRequest req, CancellationToken ct);
    Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken ct);
}