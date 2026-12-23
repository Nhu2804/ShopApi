using ShopApi.B2.Constants;
using ShopApi.B2.Models;
using ShopApi.B2.Services;
using static ShopApi.B2.Endpoints.ResultMapper;   

namespace ShopApi.B2.Endpoints;

public static class ProductEndpoints
{
    // Policy "chỉ Admin" khai báo một lần, dùng lại nhiều chỗ
    private static readonly Action<Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder> AdminOnly =
        policy => policy.RequireRole(UserRoles.Admin);

    public static void MapProductEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/products").WithTags("Products");

        // ===== AI CŨNG XEM ĐƯỢC (không cần đăng nhập) =====
        api.MapGet("/", async (string? keyword, decimal? maxPrice, int? categoryId, string? sort, int? page, int? size,
                               IProductService svc, CancellationToken ct) =>
            Results.Ok(await svc.SearchAsync(keyword, maxPrice, categoryId, sort, page, size, ct)));

        api.MapGet("/{id:int}", async (int id, IProductService svc, CancellationToken ct) =>
            ToHttp(await svc.GetByIdAsync(id, ct)));

        // ===== CHỈ ADMIN =====
        api.MapPost("/", async (CreateProductRequest req, IProductService svc, CancellationToken ct) =>
        {
            var result = await svc.CreateAsync(req, ct);
            return result.IsSuccess
                ? Results.Created($"/api/products/{result.Value!.Id}", result.Value)   // 201 + Location
                : ToHttp(result);
        }).RequireAuthorization(AdminOnly);

        api.MapPut("/{id:int}", async (int id, UpdateProductRequest req, IProductService svc, CancellationToken ct) =>
            ToHttp(await svc.UpdateAsync(id, req, ct)))
          .RequireAuthorization(AdminOnly);

        api.MapDelete("/{id:int}", async (int id, IProductService svc, CancellationToken ct) =>
        {
            var result = await svc.DeleteAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : ToHttp(result);            // 204
        }).RequireAuthorization(AdminOnly);

        api.MapPost("/import", async (IFormFile file, IProductService svc, CancellationToken ct) =>
        {
            if (file is null || file.Length == 0)
                return Results.Problem(title: "Dữ liệu không hợp lệ", detail: "Chưa chọn file", statusCode: 400);
            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
                return Results.Problem(title: "Dữ liệu không hợp lệ", detail: "Chỉ nhận file .xlsx", statusCode: 400);
            if (file.Length > 1_000_000)
                return Results.Problem(title: "Dữ liệu không hợp lệ", detail: "File tối đa 1 MB", statusCode: 400);

            await using var stream = file.OpenReadStream();
            var result = await svc.ImportAsync(stream, ct);

            if (result.Value is not null)
                return result.IsSuccess ? Results.Ok(result.Value) : Results.BadRequest(result.Value);

            return ToHttp(result);
        }).RequireAuthorization(AdminOnly)
          .DisableAntiforgery()
          .DisableValidation();

        api.MapGet("/export", async (IProductService svc, CancellationToken ct) =>
        {
            var bytes = await svc.ExportAsync(ct);
            var fileName = $"products-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx";
            return Results.File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        }).RequireAuthorization(AdminOnly);
    }

}