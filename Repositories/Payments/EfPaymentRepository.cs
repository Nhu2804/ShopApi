using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Data;
using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public class EfPaymentRepository : IPaymentRepository
{
    private readonly AppDbContext _db;
    public EfPaymentRepository(AppDbContext db) => _db = db;

    public Task<Order?> GetOrderAsync(int orderId, CancellationToken ct)
        => _db.Orders.FirstOrDefaultAsync(o => o.Id == orderId, ct);

    public Task<PaymentTransaction?> GetTransactionByRefAsync(string txnRef, CancellationToken ct)
        => _db.PaymentTransactions.FirstOrDefaultAsync(t => t.TxnRef == txnRef, ct);

    public async Task AddTransactionAsync(PaymentTransaction tx, CancellationToken ct)
        => await _db.PaymentTransactions.AddAsync(tx, ct);

    public Task<List<PaymentTransaction>> ListByOrderAsync(int orderId, CancellationToken ct)
    => _db.PaymentTransactions.AsNoTracking()
        .Where(t => t.OrderId == orderId)
        .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
        .ToListAsync(ct);

    public Task<List<PaymentTransaction>> ListAsync(PaymentTransactionStatus? status, CancellationToken ct)
    {
        var query = _db.PaymentTransactions.AsNoTracking().AsQueryable();   // chỉ đọc, không cần theo dõi

        if (status is not null)
            query = query.Where(t => t.Status == status.Value);

        return query
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Take(200)                                                      // giới hạn đủ cho danh sách quản trị của shop nhỏ
            .ToListAsync(ct);
    }

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);   // đổi trạng thái giao dịch + đơn trong MỘT transaction
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;                     // cả hai thay đổi đều bị hủy
        }
    }
}