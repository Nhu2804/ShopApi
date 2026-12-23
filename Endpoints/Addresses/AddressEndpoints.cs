using System.Security.Claims;
using ShopApi.B2.Models;
using ShopApi.B2.Services;
using static ShopApi.B2.Endpoints.ResultMapper;
using static ShopApi.B2.Endpoints.UserClaims;

namespace ShopApi.B2.Endpoints;

public static class AddressEndpoints
{
    public static void MapAddressEndpoints(this WebApplication app)
    {
        // Cả group cần đăng nhập, và mọi thao tác chỉ trên địa chỉ CỦA MÌNH
        var api = app.MapGroup("/api/addresses").WithTags("Addresses").RequireAuthorization();

        api.MapGet("/", async (ClaimsPrincipal user, IAddressService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            return Results.Ok(await svc.GetMineAsync(userId, ct));
        });

        api.MapGet("/{id:int}", async (int id, ClaimsPrincipal user, IAddressService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            return ToHttp(await svc.GetByIdAsync(userId, id, ct));
        });

        api.MapPost("/", async (AddressRequest req, ClaimsPrincipal user, IAddressService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            var result = await svc.CreateAsync(userId, req, ct);
            return result.IsSuccess
                ? Results.Created($"/api/addresses/{result.Value!.Id}", result.Value)   // 201
                : ToHttp(result);
        });

        api.MapPut("/{id:int}", async (int id, AddressRequest req, ClaimsPrincipal user, IAddressService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            return ToHttp(await svc.UpdateAsync(userId, id, req, ct));
        });

        api.MapDelete("/{id:int}", async (int id, ClaimsPrincipal user, IAddressService svc, CancellationToken ct) =>
        {
            if (!TryGetUserId(user, out var userId)) return Results.Unauthorized();
            var result = await svc.DeleteAsync(userId, id, ct);
            return result.IsSuccess ? Results.NoContent() : ToHttp(result);   // 204
        });
    }
}