using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Data;
using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public class EfReviewRepository : IReviewRepository
{
    private readonly AppDbContext _db;
    public EfReviewRepository(AppDbContext db) => _db = db;

    // Lấy đơn kèm các dòng sản phẩm
    public Task<Order?> GetOrderWithItemsAsync(int orderId, CancellationToken ct)
        => _db.Orders.AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct);

    // Bộ lọc xóa mềm của Product tự áp dụng: sản phẩm đã xóa thì trả null
    public Task<string?> GetProductNameAsync(int productId, CancellationToken ct)
        => _db.Products.Where(p => p.Id == productId)
            .Select(p => p.Name)
            .FirstOrDefaultAsync(ct);

    // Bộ lọc xóa mềm của Product tự áp dụng: sản phẩm đã xóa thì trả false
    public Task<bool> ProductExistsAsync(int productId, CancellationToken ct)
        => _db.Products.AnyAsync(p => p.Id == productId, ct);

    public Task<bool> ExistsForOrderItemAsync(int orderItemId, CancellationToken ct)
        => _db.Reviews.AnyAsync(r => r.OrderItemId == orderItemId, ct);

    public async Task<bool> AddAsync(Review review, CancellationToken ct)
    {
        _db.Reviews.Add(review);
        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            // Hai yêu cầu cùng lúc: chỉ mục duy nhất từ chối cái đến sau.
            // Kiểm tra lại: đúng là đã có đánh giá thì báo "trùng", lỗi khác thì ném tiếp
            _db.Entry(review).State = EntityState.Detached;
            if (await _db.Reviews.AnyAsync(r => r.OrderItemId == review.OrderItemId, ct))
                return false;
            throw;
        }
    }

    public async Task<ReviewRow?> GetRowByIdAsync(int id, CancellationToken ct)
    {
        var x = await _db.Reviews.AsNoTracking()
            .Where(r => r.Id == id)
            .Join(_db.Users, r => r.UserId, u => u.Id, (r, u) => new { Review = r, u.Email })
            .FirstOrDefaultAsync(ct);

        return x is null ? null : ToRow(x.Review, x.Email);
    }

    public async Task<(List<ReviewRow> Items, int Total)> GetByProductAsync(
        int productId, int page, int size, CancellationToken ct)
    {
        var query = _db.Reviews.AsNoTracking()
            .Where(r => r.ProductId == productId)
            .Join(_db.Users, r => r.UserId, u => u.Id, (r, u) => new { Review = r, u.Email });

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(x => x.Review.CreatedAt).ThenByDescending(x => x.Review.Id)   // mới nhất trước
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return (items.Select(x => ToRow(x.Review, x.Email)).ToList(), total);
    }

    public async Task<(List<AdminReviewResponse> Items, int Total)> GetAllAsync(
    int? productId, int? rating, int page, int size, CancellationToken ct)
    {
        // IgnoreQueryFilters: Admin vẫn thấy đánh giá của sản phẩm đã bị xóa mềm
        var reviews = _db.Reviews.IgnoreQueryFilters().AsNoTracking().AsQueryable();

        if (productId is not null) reviews = reviews.Where(r => r.ProductId == productId.Value);
        if (rating is not null) reviews = reviews.Where(r => r.Rating == rating.Value);

        var query = reviews
            .Join(_db.Users, r => r.UserId, u => u.Id, (r, u) => new { Review = r, u.Email })
            .Join(_db.Products, j => j.Review.ProductId, p => p.Id,
                  (j, p) => new { j.Review, j.Email, ProductName = p.Name });

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(x => x.Review.CreatedAt).ThenByDescending(x => x.Review.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return (items.Select(x => new AdminReviewResponse(
            x.Review.Id, x.Review.ProductId, x.ProductName, x.Review.UserId, x.Email,
            x.Review.Rating, x.Review.Comment, x.Review.CreatedAt, x.Review.UpdatedAt)).ToList(), total);
    }

    // Đếm số đánh giá theo (sản phẩm, mức sao): điểm trung bình tính trong code từ kết quả này
    public async Task<List<RatingCountRow>> GetRatingCountsAsync(List<int> productIds, CancellationToken ct)
    {
        var rows = await _db.Reviews.AsNoTracking()
            .Where(r => productIds.Contains(r.ProductId))
            .GroupBy(r => new { r.ProductId, r.Rating })
            .Select(g => new { g.Key.ProductId, g.Key.Rating, Count = g.Count() })
            .ToListAsync(ct);

        return rows.Select(x => new RatingCountRow(x.ProductId, x.Rating, x.Count)).ToList();
    }

    public Task<Review?> GetForUpdateAsync(int id, CancellationToken ct)
        => _db.Reviews.FirstOrDefaultAsync(r => r.Id == id, ct);

    public void Remove(Review review) => _db.Reviews.Remove(review);

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);

    private static ReviewRow ToRow(Review r, string email)
        => new(r.Id, r.ProductId, email, r.Rating, r.Comment, r.CreatedAt, r.UpdatedAt);
}