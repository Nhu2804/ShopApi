using System.Security.Claims;
using ShopApi.B2.Models;
using ShopApi.B2.Services;
using static ShopApi.B2.Endpoints.ResultMapper;
using static ShopApi.B2.Endpoints.UserClaims;

namespace ShopApi.B2.Endpoints;

public static class CartEndpoints
{
    public static void MapCartEndpoints(this WebApplication app)
    {
        // Cả group cần đăng nhập; giỏ luôn là giỏ CỦA NGƯỜI TRONG TOKEN
        var api = app.MapGroup("/api/cart").WithTags("Cart").RequireAuthorization();

        // Xem giỏ
        api.MapGet("/", async (ClaimsPrincipal user, ICartService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            return Results.Ok(await svc.GetAsync(userId, ct));
        });

        // Thêm món (đã có thì cộng dồn số lượng)
        api.MapPost("/items", async (AddCartItemRequest req, ClaimsPrincipal user, ICartService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            return ToHttp(await svc.AddItemAsync(userId, req, ct));
        });

        // Sửa số lượng của 1 món
        api.MapPut("/items/{productId:int}", async (int productId, UpdateCartItemRequest req, ClaimsPrincipal user, ICartService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            return ToHttp(await svc.UpdateItemAsync(userId, productId, req, ct));
        });

        // Xóa 1 món
        api.MapDelete("/items/{productId:int}", async (int productId, ClaimsPrincipal user, ICartService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            var result = await svc.RemoveItemAsync(userId, productId, ct);
            return result.IsSuccess ? Results.NoContent() : ToHttp(result);
        });

        // Xóa sạch giỏ
        api.MapDelete("/", async (ClaimsPrincipal user, ICartService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            await svc.ClearAsync(userId, ct);
            return Results.NoContent();
        });

        // Đặt hàng từ giỏ: body { "addressId": 3, "paymentMethod": "COD" }
        api.MapPost("/checkout", async (CheckoutRequest req, ClaimsPrincipal user, IOrderService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();

            var result = await svc.CheckoutAsync(userId, req, ct);
            return result.IsSuccess
                ? Results.Created($"/api/orders/{result.Value!.Id}", result.Value)   // 201 + Location
                : ToHttp(result);
        });
    }
}