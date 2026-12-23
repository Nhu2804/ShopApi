using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface IPaymentService
{
    Task<ServiceResult<PaymentUrlResponse>> CreatePaymentUrlAsync(int userId, int orderId, string baseUrl, CancellationToken ct);
    Task<ServiceResult<PaymentResultResponse>> HandleCallbackAsync(IDictionary<string, string> query, CancellationToken ct);
    Task<ServiceResult<List<MyPaymentResponse>>> ListMineAsync(int userId, int orderId, CancellationToken ct);
    Task<ServiceResult<List<PaymentTransactionResponse>>> ListAsync(string? status, CancellationToken ct);
}