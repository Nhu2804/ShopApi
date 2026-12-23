using System.Security.Claims;
using ShopApi.B2.Constants;
using ShopApi.B2.Models;
using ShopApi.B2.Services;
using static ShopApi.B2.Endpoints.ResultMapper;
using static ShopApi.B2.Endpoints.UserClaims;

namespace ShopApi.B2.Endpoints;

public static class ReviewEndpoints
{
    private static readonly Action<Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder> AdminOnly =
        policy => policy.RequireRole(UserRoles.Admin);

    public static void MapReviewEndpoints(this WebApplication app)
    {
        // GET /api/products/{productId}/reviews?page=1&size=10 : AI CŨNG XEM ĐƯỢC
        app.MapGet("/api/products/{productId:int}/reviews",
            async (int productId, int? page, int? size, IReviewService svc, CancellationToken ct) =>
                ToHttp(await svc.ListByProductAsync(productId, page, size, ct)))
            .WithTags("Reviews");

        // ===== CẦN ĐĂNG NHẬP =====
        var api = app.MapGroup("/api").WithTags("Reviews").RequireAuthorization();

        // POST /api/orders/{orderId}/reviews  body: { "productId": 5, "rating": 5, "comment": "Đẹp" }
        api.MapPost("/orders/{orderId:int}/reviews",
            async (int orderId, CreateReviewRequest req, ClaimsPrincipal user, IReviewService svc, CancellationToken ct) =>
            {
                if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();

                var result = await svc.CreateAsync(userId, orderId, req, ct);
                return result.IsSuccess
                    ? Results.Created($"/api/products/{result.Value!.ProductId}/reviews", result.Value)   // 201
                    : ToHttp(result);
            });

        // PUT /api/reviews/{id} : sửa đánh giá của mình
        api.MapPut("/reviews/{id:int}",
            async (int id, UpdateReviewRequest req, ClaimsPrincipal user, IReviewService svc, CancellationToken ct) =>
            {
                if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
                return ToHttp(await svc.UpdateAsync(userId, id, req, ct));
            });

        // DELETE /api/reviews/{id} : xóa đánh giá của mình
        api.MapDelete("/reviews/{id:int}",
            async (int id, ClaimsPrincipal user, IReviewService svc, CancellationToken ct) =>
            {
                if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();

                var result = await svc.DeleteMineAsync(userId, id, ct);
                return result.IsSuccess ? Results.NoContent() : ToHttp(result);     // 204
            });

        // ===== CHỈ ADMIN =====
        var admin = app.MapGroup("/api/admin/reviews")
            .WithTags("AdminReviews")
            .RequireAuthorization(AdminOnly);        

        // GET /api/admin/reviews?productId=5&rating=1&page=1&size=10 : Admin xem tất cả đánh giá
        admin.MapGet("/",
            async (int? productId, int? rating, int? page, int? size, IReviewService svc, CancellationToken ct) =>
                ToHttp(await svc.ListAllAsync(productId, rating, page, size, ct)));

        // DELETE /api/admin/reviews/{id} : gỡ đánh giá bất kỳ
        admin.MapDelete("/{id:int}",
            async (int id, IReviewService svc, CancellationToken ct) =>
            {
                var result = await svc.DeleteAnyAsync(id, ct);
                return result.IsSuccess ? Results.NoContent() : ToHttp(result);
            });
    }
}