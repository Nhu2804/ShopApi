using ShopApi.B2.Constants;
using ShopApi.B2.Models;
using ShopApi.B2.Services;
using static ShopApi.B2.Endpoints.ResultMapper;

namespace ShopApi.B2.Endpoints;

public static class CategoryEndpoints
{
    public static void MapCategoryEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/categories").WithTags("Categories");

        // ===== AI CŨNG XEM ĐƯỢC =====
        api.MapGet("/", async (ICategoryService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetAllAsync(ct)));

        api.MapGet("/{id:int}", async (int id, ICategoryService svc, CancellationToken ct) =>
            ToHttp(await svc.GetByIdAsync(id, ct)));

        // ===== CHỈ ADMIN =====
        api.MapPost("/", async (CategoryRequest req, ICategoryService svc, CancellationToken ct) =>
        {
            var result = await svc.CreateAsync(req, ct);
            return result.IsSuccess
                ? Results.Created($"/api/categories/{result.Value!.Id}", result.Value)   // 201
                : ToHttp(result);
        }).RequireAuthorization(policy => policy.RequireRole(UserRoles.Admin));

        api.MapPut("/{id:int}", async (int id, CategoryRequest req, ICategoryService svc, CancellationToken ct) =>
            ToHttp(await svc.UpdateAsync(id, req, ct)))
          .RequireAuthorization(policy => policy.RequireRole(UserRoles.Admin));

        api.MapDelete("/{id:int}", async (int id, ICategoryService svc, CancellationToken ct) =>
        {
            var result = await svc.DeleteAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : ToHttp(result);   // 204
        }).RequireAuthorization(policy => policy.RequireRole(UserRoles.Admin));
    }
}