using ShopApi.B2.Models;

namespace ShopApi.B2.Repositories;

public interface IAddressRepository
{
    Task<List<Address>> GetByUserAsync(int userId, CancellationToken ct);
    Task AddAsync(Address address, CancellationToken ct);
    void Remove(Address address);
    Task SaveAsync(CancellationToken ct);
}