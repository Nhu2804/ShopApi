using Microsoft.AspNetCore.Mvc;
using ShopApi.B2.Constants;
using ShopApi.B2.Services;
using static ShopApi.B2.Endpoints.ResultMapper;

namespace ShopApi.B2.Endpoints;

public static class ReportEndpoints
{
    public static void MapReportEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/admin/reports").WithTags("AdminReports")
            .RequireAuthorization(policy => policy.RequireRole(UserRoles.Admin));

        // GET /api/admin/reports/revenue?from=2026-12-01&to=2026-12-31&groupBy=day
        api.MapGet("/revenue", async (
                [FromQuery(Name = "from")] DateOnly? fromDate,
                [FromQuery(Name = "to")] DateOnly? toDate,
                string? groupBy,
                IReportService svc, CancellationToken ct) =>
            ToHttp(await svc.GetRevenueAsync(fromDate, toDate, groupBy, ct)));

        // GET /api/admin/reports/top-products?from=2026-12-01&to=2026-12-31&top=5
        api.MapGet("/top-products", async (
                [FromQuery(Name = "from")] DateOnly? fromDate,
                [FromQuery(Name = "to")] DateOnly? toDate,
                int? top,
                IReportService svc, CancellationToken ct) =>
            ToHttp(await svc.GetTopProductsAsync(fromDate, toDate, top, ct)));
    }
}