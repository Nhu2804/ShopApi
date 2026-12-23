using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Data;
using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public class EfAddressRepository : IAddressRepository
{
    private readonly AppDbContext _db;
    public EfAddressRepository(AppDbContext db) => _db = db;

    public Task<List<Address>> GetByUserAsync(int userId, CancellationToken ct) =>
        _db.Addresses
            .Where(a => a.UserId == userId)          // QUAN TRỌNG: luôn lọc theo chủ sở hữu
            .OrderByDescending(a => a.IsDefault)     // mặc định lên đầu
            .ThenBy(a => a.Id)
            .ToListAsync(ct);

    public async Task AddAsync(Address address, CancellationToken ct) =>
        await _db.Addresses.AddAsync(address, ct);

    public void Remove(Address address) => _db.Addresses.Remove(address);

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}