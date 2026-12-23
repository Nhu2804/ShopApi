using ShopApi.B2.Models;
using ShopApi.B2.Repositories;

namespace ShopApi.B2.Services;

public class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _repo;
    public CategoryService(ICategoryRepository repo) => _repo = repo;

    public async Task<List<CategoryResponse>> GetAllAsync(CancellationToken ct)
    {
        var items = await _repo.GetAllAsync(ct);
        return items.Select(ToResponse).ToList();
    }

    public async Task<ServiceResult<CategoryResponse>> GetByIdAsync(int id, CancellationToken ct)
    {
        var c = await _repo.GetByIdAsync(id, ct);
        return c is null
            ? ServiceResult<CategoryResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy danh mục")
            : ServiceResult<CategoryResponse>.Success(ToResponse(c));
    }

    public async Task<ServiceResult<CategoryResponse>> CreateAsync(CategoryRequest req, CancellationToken ct)
    {
        var name = req.Name.Trim();

        // Luật cần database nên kiểm tra ở service (attribute chỉ kiểm tra hình dạng)
        if (await _repo.NameExistsAsync(name, null, ct))
            return ServiceResult<CategoryResponse>.Fail(ResultStatus.Conflict, "Tên danh mục đã tồn tại");

        var category = new Category { Name = name };
        await _repo.AddAsync(category, ct);
        await _repo.SaveAsync(ct);
        return ServiceResult<CategoryResponse>.Success(ToResponse(category));
    }

    public async Task<ServiceResult<CategoryResponse>> UpdateAsync(int id, CategoryRequest req, CancellationToken ct)
    {
        var category = await _repo.GetByIdAsync(id, ct);
        if (category is null)
            return ServiceResult<CategoryResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy danh mục");

        var name = req.Name.Trim();
        if (await _repo.NameExistsAsync(name, id, ct))      // loại trừ chính nó
            return ServiceResult<CategoryResponse>.Fail(ResultStatus.Conflict, "Tên danh mục đã tồn tại");

        category.Name = name;
        await _repo.SaveAsync(ct);
        return ServiceResult<CategoryResponse>.Success(ToResponse(category));
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken ct)
    {
        var category = await _repo.GetByIdAsync(id, ct);
        if (category is null)
            return ServiceResult<bool>.Fail(ResultStatus.NotFound, "Không tìm thấy danh mục");

        // Còn sản phẩm đang bán thì không cho xóa
        if (await _repo.HasProductsAsync(id, ct))
            return ServiceResult<bool>.Fail(ResultStatus.Conflict,
                "Danh mục còn sản phẩm, hãy chuyển hoặc xóa các sản phẩm trước");

        _repo.Remove(category);
        await _repo.SaveAsync(ct);
        return ServiceResult<bool>.Success(true);
    }

    private static CategoryResponse ToResponse(Category c) => new(c.Id, c.Name);
}