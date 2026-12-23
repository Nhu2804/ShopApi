using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface IProductService
{
    Task<PagedResult<ProductResponse>> SearchAsync(string? keyword, decimal? maxPrice, int? categoryId,
                                               string? sort, int? page, int? size, CancellationToken ct);
    Task<ServiceResult<ProductResponse>> GetByIdAsync(int id, CancellationToken ct);
    Task<ServiceResult<ProductResponse>> CreateAsync(CreateProductRequest req, CancellationToken ct);
    Task<ServiceResult<ProductResponse>> UpdateAsync(int id, UpdateProductRequest req, CancellationToken ct);
    Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken ct);
    Task<ServiceResult<ImportResult>> ImportAsync(Stream file, CancellationToken ct);
    Task<byte[]> ExportAsync(CancellationToken ct);     // trả về nội dung file .xlsx dưới dạng mảng byte
}