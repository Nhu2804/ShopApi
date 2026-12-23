using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

// Hợp đồng truy cập dữ liệu: Tuần 5 chỉ cần viết thêm bản dùng database
public interface IProductRepository
{
    Task<(List<Product> Items, int Total)> SearchAsync(string? keyword, decimal? maxPrice, int? categoryId, string? sort,
                                                   int page, int size, CancellationToken ct);
    Task<Product?> GetByIdAsync(int id, CancellationToken ct);
    Task<Product> AddAsync(string name, decimal price, int categoryId, int stock, CancellationToken ct);
    Task<Product?> UpdateAsync(int id, string name, decimal price, int categoryId, int stock, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);                              // false = không thấy
    Task<List<Product>> GetByIdsAsync(List<int> ids, CancellationToken ct);     // CÓ theo dõi để sửa
    Task<List<string>> GetAllNamesAsync(CancellationToken ct);
    Task<bool> SaveImportAsync(List<Product> toAdd, CancellationToken ct);      // false = kho vừa bị người khác đổi
    Task<List<Product>> GetAllForExportAsync(int max, CancellationToken ct); 
}