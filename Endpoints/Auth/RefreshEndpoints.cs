using ShopApi.B2.Models;
using ShopApi.B2.Services;
using static ShopApi.B2.Endpoints.ResultMapper;

namespace ShopApi.B2.Endpoints;

public static class RefreshEndpoints
{
    public static void MapRefreshEndpoints(this WebApplication app)
    {
        // KHÔNG RequireAuthorization: người dùng gọi vì access token đã hết hạn.
        // Bản thân refresh token chính là "chứng minh danh tính".
        var api = app.MapGroup("/api/auth").WithTags("Auth");

        // POST /api/auth/refresh   body: { "refreshToken": "..." }
        api.MapPost("/refresh", async (RefreshRequest req, IRefreshTokenService svc, CancellationToken ct) =>
            ToHttp(await svc.RefreshAsync(req.RefreshToken, ct)));

        // POST /api/auth/logout    body: { "refreshToken": "..." }
        api.MapPost("/logout", async (RefreshRequest req, IRefreshTokenService svc, CancellationToken ct) =>
        {
            await svc.RevokeAsync(req.RefreshToken, ct);
            return Results.NoContent();        // 204, luôn thành công (không tiết lộ token có tồn tại hay không)
        });
    }
}