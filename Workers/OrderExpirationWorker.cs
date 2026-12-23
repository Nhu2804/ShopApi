using Microsoft.Extensions.Options;
using ShopApi.B2.Models;
using ShopApi.B2.Repositories;
using ShopApi.B2.Services;

namespace ShopApi.B2.Workers;

public class OrderExpirationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OrderExpirationOptions _options;
    private readonly ILogger<OrderExpirationWorker> _log;

    public OrderExpirationWorker(IServiceScopeFactory scopeFactory,
                                 IOptions<OrderExpirationOptions> options,
                                 ILogger<OrderExpirationWorker> log)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.ScanIntervalSeconds));
        try
        {
            do { await ScanOnceAsync(stoppingToken); }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }      // tắt ứng dụng: thoát nhẹ nhàng
    }

    private async Task ScanOnceAsync(CancellationToken ct)
    {
        List<int> ids;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var repo = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            ids = await repo.GetExpiredVnPayOrderIdsAsync(DateTime.UtcNow, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogError(ex, "Lỗi tìm đơn quá hạn thanh toán");
            return;
        }

        foreach (var id in ids)
        {
            try
            {
                // Mỗi đơn một scope (một DbContext riêng): đơn lỗi không ảnh hưởng đơn khác
                await using var scope = _scopeFactory.CreateAsyncScope();
                var svc = scope.ServiceProvider.GetRequiredService<IOrderService>();
                await svc.ExpirePendingVnPayOrderAsync(id, DateTime.UtcNow, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _log.LogError(ex, "Lỗi tự động hủy đơn {OrderId}", id);
            }
        }
    }
}