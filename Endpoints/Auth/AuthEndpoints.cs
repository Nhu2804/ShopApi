using ShopApi.B2.Models;
using ShopApi.B2.Services;
using System.Security.Claims;
using static ShopApi.B2.Endpoints.ResultMapper;      

namespace ShopApi.B2.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/auth").WithTags("Auth");

        // Đăng ký xong trả luôn cặp token
        api.MapPost("/register", async (RegisterRequest req, IAuthService svc, CancellationToken ct) =>
            ToHttp(await svc.RegisterAsync(req, ct)));

        // Sai thông tin: service trả Unauthorized -> ToHttp đổi thành 401
        api.MapPost("/login", async (LoginRequest req, IAuthService svc, CancellationToken ct) =>
            ToHttp(await svc.LoginAsync(req, ct)));

        // Xem thông tin người đang đăng nhập (đọc cả tên claim của JWT và tên claim của .NET)
        api.MapGet("/me", (ClaimsPrincipal user) =>
        {
            return Results.Ok(new
            {
                id = user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier),
                email = user.FindFirstValue("email") ?? user.FindFirstValue(ClaimTypes.Email),
                role = user.FindFirstValue(ClaimTypes.Role)
            });
        }).RequireAuthorization();
    }
}