using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public interface IPaymentRepository
{
    Task<Order?> GetOrderAsync(int orderId, CancellationToken ct);                              // CÓ theo dõi để đổi trạng thái
    Task<PaymentTransaction?> GetTransactionByRefAsync(string txnRef, CancellationToken ct);    // CÓ theo dõi
    Task AddTransactionAsync(PaymentTransaction tx, CancellationToken ct);
    Task<List<PaymentTransaction>> ListByOrderAsync(int orderId, CancellationToken ct);
    Task<List<PaymentTransaction>> ListAsync(PaymentTransactionStatus? status, CancellationToken ct);
    Task<bool> SaveAsync(CancellationToken ct);                                                 // false = bị xung đột đồng thời
}