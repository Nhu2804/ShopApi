using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface IAddressService
{
    Task<List<AddressResponse>> GetMineAsync(int userId, CancellationToken ct);
    Task<ServiceResult<AddressResponse>> GetByIdAsync(int userId, int id, CancellationToken ct);
    Task<ServiceResult<AddressResponse>> CreateAsync(int userId, AddressRequest req, CancellationToken ct);
    Task<ServiceResult<AddressResponse>> UpdateAsync(int userId, int id, AddressRequest req, CancellationToken ct);
    Task<ServiceResult<bool>> DeleteAsync(int userId, int id, CancellationToken ct);
}