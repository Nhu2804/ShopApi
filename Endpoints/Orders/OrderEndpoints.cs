using ShopApi.B2.Constants;
using ShopApi.B2.Models;
using ShopApi.B2.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using static ShopApi.B2.Endpoints.ResultMapper;

namespace ShopApi.B2.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this WebApplication app)
    {
        // Cả group cần đăng nhập (mọi role)
        var api = app.MapGroup("/api/orders").WithTags("Orders").RequireAuthorization();

        api.MapPost("/", async (CreateOrderRequest req, ClaimsPrincipal user, IOrderService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();

            var result = await svc.CreateAsync(userId, req, ct);
            return result.IsSuccess
                ? Results.Created($"/api/orders/{result.Value!.Id}", result.Value)    // 201 + Location
                : ToHttp(result);
        });

        // GET /api/orders?page=1&size=10 : đơn hàng, có phân trang
        api.MapGet("/", async (int? page, int? size, ClaimsPrincipal user, IOrderService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            return Results.Ok(await svc.GetMineAsync(userId, page, size, ct));
        });

        api.MapGet("/{id:int}", async (int id, ClaimsPrincipal user, IOrderService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            return ToHttp(await svc.GetByIdAsync(userId, id, ct));
        });

        // POST /api/orders/5/cancel : User tự hủy đơn của mình (chỉ khi còn Pending)
        api.MapPost("/{id:int}/cancel", async (int id, ClaimsPrincipal user, IOrderService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            return ToHttp(await svc.CancelMineAsync(userId, id, ct));
        });

        // Nhóm Admin: chỉ role Admin (người khác nhận 403)
        var admin = app.MapGroup("/api/admin/orders").WithTags("AdminOrders")
            .RequireAuthorization(policy => policy.RequireRole(UserRoles.Admin));

        // GET /api/admin/orders?userId=3&page=1&size=10 : tất cả đơn (Admin), lọc theo người đặt, có phân trang
        admin.MapGet("/", async (int? userId, int? page, int? size, IOrderService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetAllAsync(userId, page, size, ct)));

        // PATCH /api/admin/orders/5/status  : đổi trạng thái đơn
        admin.MapPatch("/{id:int}/status", async (int id, UpdateOrderStatusRequest req, IOrderService svc, CancellationToken ct) =>
            ToHttp(await svc.UpdateStatusAsync(id, req, ct)));
    }

    // UserId luôn lấy từ token, KHÔNG nhận từ client
    private static bool TryGetUserId(ClaimsPrincipal user, out int userId)
    {
        var raw = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out userId);
    }

}