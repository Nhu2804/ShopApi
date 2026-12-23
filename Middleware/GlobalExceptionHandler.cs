using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ShopApi.B2.Middleware;

// Mọi lỗi chưa được bắt ở đâu đó sẽ rơi vào đây
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _log;
    private readonly IHostEnvironment _env;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> log, IHostEnvironment env)
    {
        _log = log;
        _env = env;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        // Client hủy request (đóng tab...) không phải lỗi, không cần ghi log lỗi
        if (ex is OperationCanceledException) return true;

        // Ghi log ĐẦY ĐỦ (kèm stack trace) để mình xem
        _log.LogError(ex, "Lỗi chưa xử lý tại {Method} {Path}", ctx.Request.Method, ctx.Request.Path);

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Lỗi hệ thống",
            // Khi phát triển thì cho xem nội dung lỗi; khi chạy thật thì giấu đi
            Detail = _env.IsDevelopment() ? ex.Message : "Đã xảy ra lỗi, vui lòng thử lại sau."
        };
        problem.Extensions["traceId"] = ctx.TraceIdentifier;   // mã để đối chiếu với log

        ctx.Response.StatusCode = problem.Status.Value;
        await ctx.Response.WriteAsJsonAsync(problem, ct);
        return true;   // true = đã xử lý xong, không cần chuyển cho handler khác
    }
}