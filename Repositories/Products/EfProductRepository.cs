using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Data;
using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public class EfProductRepository : IProductRepository
{
    private readonly AppDbContext _db;

    // DbContext do DI đưa vào (constructor injection)
    public EfProductRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<(List<Product> Items, int Total)> SearchAsync(string? keyword, decimal? maxPrice, int? categoryId,
                                                                string? sort, int page, int size, CancellationToken ct)
    {
        // Chưa Include vội: đếm tổng không cần nạp Category
        IQueryable<Product> query = _db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(x => EF.Functions.Like(x.Name, $"%{keyword}%"));

        if (maxPrice is not null)
            query = query.Where(x => x.Price <= maxPrice.Value);

        if (categoryId is not null)
            query = query.Where(x => x.CategoryId == categoryId.Value);

        // Đếm TỔNG số dòng khớp bộ lọc (trước khi cắt trang): SELECT COUNT(*) ...
        var total = await query.CountAsync(ct);

        // Sắp xếp. ThenBy(Id) làm thứ tự ổn định, nếu thiếu thì các trang có thể trùng hoặc sót dòng
        query = sort?.ToLowerInvariant() switch
        {
            "name" => query.OrderBy(x => x.Name).ThenBy(x => x.Id),
            "name_desc" => query.OrderByDescending(x => x.Name).ThenBy(x => x.Id),
            "price_desc" => query.OrderByDescending(x => x.Price).ThenBy(x => x.Id),
            _ => query.OrderBy(x => x.Price).ThenBy(x => x.Id)
        };

        // Lấy đúng 1 trang. Include Category ở đây vì chỉ cần cho các dòng được trả về
        var items = await query
            .Include(x => x.Category)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return (items, total);
    }

    public Task<Product?> GetByIdAsync(int id, CancellationToken ct)
        => _db.Products.Include(x => x.Category).AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<Product> AddAsync(string name, decimal price, int categoryId, int stock, CancellationToken ct)
    {
        var product = new Product { Name = name, Price = price, CategoryId = categoryId, Stock = stock };   // thêm Stock
        _db.Products.Add(product);
        await _db.SaveChangesAsync(ct);
        await _db.Entry(product).Reference(p => p.Category).LoadAsync(ct);
        return product;
    }

    public async Task<Product?> UpdateAsync(int id, string name, decimal price, int categoryId, int stock, CancellationToken ct)
    {
        var product = await _db.Products.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (product is null) return null;

        product.Name = name;
        product.Price = price;
        product.CategoryId = categoryId;
        product.Stock = stock;                        // thêm Stock
        await _db.SaveChangesAsync(ct);
        await _db.Entry(product).Reference(p => p.Category).LoadAsync(ct);
        return product;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var product = await _db.Products.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (product is null) return false;

        _db.Products.Remove(product);           // đánh dấu "cần xóa"
        await _db.SaveChangesAsync(ct);         // DELETE
        return true;
    }

    public Task<List<Product>> GetByIdsAsync(List<int> ids, CancellationToken ct)
    => _db.Products.Where(p => ids.Contains(p.Id)).ToListAsync(ct);    

    public Task<List<string>> GetAllNamesAsync(CancellationToken ct)
        => _db.Products.AsNoTracking().Select(p => p.Name).ToListAsync(ct);

    public Task<List<Product>> GetAllForExportAsync(int max, CancellationToken ct)
        => _db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .OrderBy(p => p.Id)
            .Take(max)
            .ToListAsync(ct);

    public async Task<bool> SaveImportAsync(List<Product> toAdd, CancellationToken ct)
    {
        try
        {
            _db.Products.AddRange(toAdd);
            await _db.SaveChangesAsync(ct);    // INSERT dòng mới + UPDATE dòng sửa, cùng một transaction
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}