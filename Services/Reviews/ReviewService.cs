using Microsoft.Extensions.Options;
using ShopApi.B2.Models;
using ShopApi.B2.Repositories;

namespace ShopApi.B2.Services;

public class ReviewService : IReviewService
{
    private readonly IReviewRepository _repo;
    private readonly PagingOptions _paging;
    private readonly ILogger<ReviewService> _log;

    public ReviewService(IReviewRepository repo, IOptions<PagingOptions> paging, ILogger<ReviewService> log)
    {
        _repo = repo;
        _paging = paging.Value;
        _log = log;
    }

    // ===== VIẾT ĐÁNH GIÁ =====
    public async Task<ServiceResult<ReviewResponse>> CreateAsync(
        int userId, int orderId, CreateReviewRequest req, CancellationToken ct)
    {
        // 1. Đơn phải tồn tại và là của mình 
        var order = await _repo.GetOrderWithItemsAsync(orderId, ct);
        if (order is null || order.UserId != userId)
            return ServiceResult<ReviewResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy đơn hàng");

        // 2. Phải nhận hàng rồi mới được đánh giá
        if (order.Status != OrderStatus.Delivered)
            return ServiceResult<ReviewResponse>.Fail(ResultStatus.Conflict,
                $"Chỉ đánh giá được khi đơn đã giao thành công (đơn đang ở trạng thái {order.Status})");

        // 3. Sản phẩm phải nằm trong đơn này
        var item = order.Items.FirstOrDefault(i => i.ProductId == req.ProductId);
        if (item is null)
            return ServiceResult<ReviewResponse>.Fail(ResultStatus.NotFound, "Đơn hàng không có sản phẩm này");

        // 4. Sản phẩm đã bị xóa thì không đánh giá mới
        if (!await _repo.ProductExistsAsync(req.ProductId, ct))
            return ServiceResult<ReviewResponse>.Fail(ResultStatus.NotFound, "Sản phẩm không còn tồn tại");

        // 5. Dòng này đã được đánh giá chưa
        const string duplicated = "Bạn đã đánh giá sản phẩm này cho đơn hàng này, hãy sửa đánh giá cũ";
        if (await _repo.ExistsForOrderItemAsync(item.Id, ct))
            return ServiceResult<ReviewResponse>.Fail(ResultStatus.Conflict, duplicated);

        var review = new Review
        {
            ProductId = req.ProductId,
            UserId = userId,
            OrderItemId = item.Id,
            Rating = req.Rating,
            Comment = CleanComment(req.Comment),
            CreatedAt = DateTime.UtcNow
        };

        // Hai yêu cầu cùng lúc: chỉ mục duy nhất trong DB từ chối cái đến sau
        if (!await _repo.AddAsync(review, ct))
            return ServiceResult<ReviewResponse>.Fail(ResultStatus.Conflict, duplicated);

        _log.LogInformation("User {UserId} đánh giá sản phẩm {ProductId} ({Rating} sao) cho đơn {OrderId}",
            userId, req.ProductId, req.Rating, orderId);

        var row = await _repo.GetRowByIdAsync(review.Id, ct);
        return ServiceResult<ReviewResponse>.Success(ToResponse(row!));
    }

    // ===== SỬA đánh giá của chính mình =====
    public async Task<ServiceResult<ReviewResponse>> UpdateAsync(
        int userId, int id, UpdateReviewRequest req, CancellationToken ct)
    {
        var review = await _repo.GetForUpdateAsync(id, ct);
        if (review is null || review.UserId != userId)
            return ServiceResult<ReviewResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy đánh giá");

        review.Rating = req.Rating;
        review.Comment = CleanComment(req.Comment);
        review.UpdatedAt = DateTime.UtcNow;
        await _repo.SaveAsync(ct);

        var row = await _repo.GetRowByIdAsync(id, ct);
        return ServiceResult<ReviewResponse>.Success(ToResponse(row!));
    }

    // ===== XÓA đánh giá của chính mình =====
    public async Task<ServiceResult<bool>> DeleteMineAsync(int userId, int id, CancellationToken ct)
    {
        var review = await _repo.GetForUpdateAsync(id, ct);
        if (review is null || review.UserId != userId)
            return ServiceResult<bool>.Fail(ResultStatus.NotFound, "Không tìm thấy đánh giá");

        _repo.Remove(review);
        await _repo.SaveAsync(ct);
        return ServiceResult<bool>.Success(true);
    }

    // ===== ADMIN gỡ đánh giá bất kỳ =====
    public async Task<ServiceResult<bool>> DeleteAnyAsync(int id, CancellationToken ct)
    {
        var review = await _repo.GetForUpdateAsync(id, ct);
        if (review is null)
            return ServiceResult<bool>.Fail(ResultStatus.NotFound, "Không tìm thấy đánh giá");

        _repo.Remove(review);
        await _repo.SaveAsync(ct);
        _log.LogInformation("Admin đã gỡ đánh giá {ReviewId}", id);
        return ServiceResult<bool>.Success(true);
    }

    // ===== XEM đánh giá của một sản phẩm (ai cũng xem được) =====
    public async Task<ServiceResult<ProductReviewsResponse>> ListByProductAsync(
        int productId, int? page, int? size, CancellationToken ct)
    {
        // Lấy luôn tên sản phẩm; null = không có hoặc đã bị xóa
        var productName = await _repo.GetProductNameAsync(productId, ct);
        if (productName is null)
            return ServiceResult<ProductReviewsResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy sản phẩm");

        var (p, s) = PagingHelper.Normalize(page, size, _paging);
        var (rows, total) = await _repo.GetByProductAsync(productId, p, s, ct);

        // Điểm trung bình tính lại mỗi lần xem từ chính các đánh giá (không lưu sẵn nên không bao giờ lệch)
        var counts = await _repo.GetRatingCountsAsync(new List<int> { productId }, ct);
        var summary = BuildSummary(counts);

        var paged = new PagedResult<ReviewResponse>(rows.Select(ToResponse).ToList(), p, s, total);
        return ServiceResult<ProductReviewsResponse>.Success(
            new ProductReviewsResponse(productName, summary, paged));
    }

    // Tổng hợp: trung bình (làm tròn 1 chữ số), tổng số, số lượt theo từng mức sao.
    // public static để GĐ 6 (danh sách sản phẩm) dùng lại
    public static RatingSummary BuildSummary(IEnumerable<RatingCountRow> rows)
    {
        var distribution = Enumerable.Range(1, 5).ToDictionary(star => star, _ => 0);
        foreach (var r in rows)
            if (distribution.ContainsKey(r.Rating))
                distribution[r.Rating] += r.Count;

        var count = distribution.Values.Sum();
        double? average = count == 0
            ? null
            : Math.Round(distribution.Sum(kv => kv.Key * kv.Value) / (double)count, 1, MidpointRounding.AwayFromZero);

        return new RatingSummary(average, count, distribution);
    }

    // ===== ADMIN xem tất cả đánh giá để kiểm duyệt =====
    public async Task<ServiceResult<PagedResult<AdminReviewResponse>>> ListAllAsync(
        int? productId, int? rating, int? page, int? size, CancellationToken ct)
    {
        if (rating is < 1 or > 5)
            return ServiceResult<PagedResult<AdminReviewResponse>>.Fail(ResultStatus.Invalid, "rating chỉ nhận từ 1 đến 5");

        var (p, s) = PagingHelper.Normalize(page, size, _paging);
        var (items, total) = await _repo.GetAllAsync(productId, rating, p, s, ct);
        return ServiceResult<PagedResult<AdminReviewResponse>>.Success(new PagedResult<AdminReviewResponse>(items, p, s, total));
    }

    private static ReviewResponse ToResponse(ReviewRow r)
        => new(r.Id, r.ProductId, MaskEmail(r.UserEmail), r.Rating, r.Comment, r.CreatedAt, r.UpdatedAt);

    // an@gmail.com -> a***@gmail.com (bảo vệ riêng tư người viết)
    private static string MaskEmail(string email)
    {
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : $"{email[0]}***{email[at..]}";
    }

    // Bỏ khoảng trắng thừa; nhận xét trống thì lưu null
    private static string? CleanComment(string? comment)
        => string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
}