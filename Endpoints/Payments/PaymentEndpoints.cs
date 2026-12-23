using System.Security.Claims;
using ShopApi.B2.Models;
using ShopApi.B2.Services;
using static ShopApi.B2.Endpoints.ResultMapper;
using static ShopApi.B2.Endpoints.UserClaims;

namespace ShopApi.B2.Endpoints;

public static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/payments/vnpay").WithTags("Payments");

        // POST /api/payments/vnpay/create  body: { "orderId": 12 } : lấy yêu cầu thanh toán (cần đăng nhập)
        api.MapPost("/create", async (CreatePaymentRequest req, ClaimsPrincipal user, HttpContext http,
                                      IPaymentService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();

            var baseUrl = $"{http.Request.Scheme}://{http.Request.Host}";
            return ToHttp(await svc.CreatePaymentUrlAsync(userId, req.OrderId, baseUrl, ct));
        }).RequireAuthorization();

        // GET /api/orders/{orderId}/payments : khách xem trạng thái thanh toán của đơn mình
        app.MapGroup("/api/orders").WithTags("Payments").RequireAuthorization()
            .MapGet("/{orderId:int}/payments", async (int orderId, ClaimsPrincipal user,
                                                     IPaymentService svc, CancellationToken ct) =>
            {
                if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
                return ToHttp(await svc.ListMineAsync(userId, orderId, ct));
            });

        // ===== Admin xem giao dịch =====
        var admin = app.MapGroup("/api/admin/payments")
            .WithTags("AdminPayments")
            .RequireAuthorization("AdminOnly");          // dùng đúng tên policy mà nhóm /api/admin/orders đang dùng

        // GET /api/admin/payments?status=NeedsRefund : danh sách giao dịch (lọc theo trạng thái, tùy chọn)
        admin.MapGet("/", async (string? status, IPaymentService svc, CancellationToken ct)
            => ToHttp(await svc.ListAsync(status, ct)));
    }
}