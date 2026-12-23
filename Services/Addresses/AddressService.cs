using ShopApi.B2.Models;
using ShopApi.B2.Repositories;

namespace ShopApi.B2.Services;

public class AddressService : IAddressService
{
    private const int MaxAddressesPerUser = 10;   // giới hạn để tránh bị spam dữ liệu
    private readonly IAddressRepository _repo;

    public AddressService(IAddressRepository repo) => _repo = repo;

    public async Task<List<AddressResponse>> GetMineAsync(int userId, CancellationToken ct) =>
        (await _repo.GetByUserAsync(userId, ct)).Select(ToResponse).ToList();

    public async Task<ServiceResult<AddressResponse>> GetByIdAsync(int userId, int id, CancellationToken ct)
    {
        var list = await _repo.GetByUserAsync(userId, ct);
        var found = list.FirstOrDefault(a => a.Id == id);
        // Địa chỉ của người khác cũng trả NotFound (không để lộ là "có tồn tại")
        return found is null
            ? ServiceResult<AddressResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy địa chỉ")
            : ServiceResult<AddressResponse>.Success(ToResponse(found));
    }

    public async Task<ServiceResult<AddressResponse>> CreateAsync(int userId, AddressRequest req, CancellationToken ct)
    {
        var list = await _repo.GetByUserAsync(userId, ct);
        if (list.Count >= MaxAddressesPerUser)
            return ServiceResult<AddressResponse>.Fail(ResultStatus.Invalid,
                $"Tối đa {MaxAddressesPerUser} địa chỉ");

        var address = new Address { UserId = userId };
        Apply(address, req);

        // Địa chỉ đầu tiên luôn là mặc định; hoặc người dùng chọn đặt làm mặc định
        if (list.Count == 0 || req.IsDefault)
        {
            foreach (var other in list) other.IsDefault = false;   // bỏ mặc định cũ
            address.IsDefault = true;
        }

        await _repo.AddAsync(address, ct);
        await _repo.SaveAsync(ct);          // 1 lần lưu = 1 transaction: bỏ mặc định cũ + thêm mới cùng xong
        return ServiceResult<AddressResponse>.Success(ToResponse(address));
    }

    public async Task<ServiceResult<AddressResponse>> UpdateAsync(int userId, int id, AddressRequest req, CancellationToken ct)
    {
        var list = await _repo.GetByUserAsync(userId, ct);
        var address = list.FirstOrDefault(a => a.Id == id);
        if (address is null)
            return ServiceResult<AddressResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy địa chỉ");

        Apply(address, req);

        // Chỉ cho BẬT mặc định. Muốn đổi mặc định: đặt địa chỉ khác làm mặc định
        // (luôn phải có đúng 1 mặc định nên không cho tắt trực tiếp)
        if (req.IsDefault)
        {
            foreach (var other in list.Where(a => a.Id != id)) other.IsDefault = false;
            address.IsDefault = true;
        }

        await _repo.SaveAsync(ct);
        return ServiceResult<AddressResponse>.Success(ToResponse(address));
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int userId, int id, CancellationToken ct)
    {
        var list = await _repo.GetByUserAsync(userId, ct);
        var address = list.FirstOrDefault(a => a.Id == id);
        if (address is null)
            return ServiceResult<bool>.Fail(ResultStatus.NotFound, "Không tìm thấy địa chỉ");

        _repo.Remove(address);

        // Xóa đúng địa chỉ mặc định mà còn địa chỉ khác: chuyển mặc định cho cái còn lại đầu tiên
        if (address.IsDefault)
        {
            var next = list.FirstOrDefault(a => a.Id != id);
            if (next is not null) next.IsDefault = true;
        }

        await _repo.SaveAsync(ct);
        return ServiceResult<bool>.Success(true);
    }

    // Chép dữ liệu từ request vào entity (Trim: bỏ khoảng trắng thừa 2 đầu)
    private static void Apply(Address a, AddressRequest r)
    {
        a.RecipientName = r.RecipientName.Trim();
        a.Phone = r.Phone.Trim();
        a.Street = r.Street.Trim();
        a.Ward = r.Ward.Trim();
        a.District = r.District.Trim();
        a.City = r.City.Trim();
    }

    private static AddressResponse ToResponse(Address a) =>
        new(a.Id, a.RecipientName, a.Phone, a.Street, a.Ward, a.District, a.City, a.IsDefault);
}