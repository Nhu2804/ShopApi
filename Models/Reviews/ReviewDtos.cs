using System.ComponentModel.DataAnnotations;

namespace ShopApi.B2.Models;

// ----- Client GỬI LÊN -----
public record CreateReviewRequest(
    [Range(1, int.MaxValue, ErrorMessage = "ProductId là bắt buộc")] int ProductId,
    [Range(1, 5, ErrorMessage = "Rating phải từ 1 đến 5")] int Rating,
    [StringLength(1000, ErrorMessage = "Nhận xét tối đa 1000 ký tự")] string? Comment = null);

public record UpdateReviewRequest(
    [Range(1, 5, ErrorMessage = "Rating phải từ 1 đến 5")] int Rating,
    [StringLength(1000, ErrorMessage = "Nhận xét tối đa 1000 ký tự")] string? Comment = null);

// ----- Server TRẢ VỀ -----
public record ReviewResponse(int Id, int ProductId, string Reviewer, int Rating, string? Comment,
                             DateTime CreatedAt, DateTime? UpdatedAt);

// Distribution: số lượt theo từng mức sao
public record RatingSummary(double? Average, int Count, Dictionary<int, int> Distribution);

public record ProductReviewsResponse(string ProductName, RatingSummary Summary,
                                     PagedResult<ReviewResponse> Reviews);

public record ReviewRow(int Id, int ProductId, string UserEmail, int Rating, string? Comment,
                        DateTime CreatedAt, DateTime? UpdatedAt);

public record RatingCountRow(int ProductId, int Rating, int Count);
// Dành cho Admin kiểm duyệt: có email đầy đủ và tên sản phẩm
public record AdminReviewResponse(int Id, int ProductId, string ProductName, int UserId, string UserEmail,
                                  int Rating, string? Comment, DateTime CreatedAt, DateTime? UpdatedAt);