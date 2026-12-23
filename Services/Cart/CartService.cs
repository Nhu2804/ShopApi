using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Models;
using ShopApi.B2.Repositories;

namespace ShopApi.B2.Services;

public class CartService : ICartService
{
    private const int MaxQuantityPerItem = 99;   // tối đa mỗi dòng
    private const int MaxDistinctItems = 50;     // tối đa số loại sản phẩm trong giỏ

    private readonly ICartRepository _repo;
    public CartService(ICartRepository repo) => _repo = repo;

    public async Task<CartResponse> GetAsync(int userId, CancellationToken ct)
    {
        var items = await _repo.GetByUserAsync(userId, ct);

        var lines = items.Select(i => new CartItemResponse(
            i.ProductId, i.Product.Name, i.Product.Price,
            i.Quantity, i.Product.Price * i.Quantity, i.Product.Stock)).ToList();

        return new CartResponse(lines, lines.Sum(l => l.Quantity), lines.Sum(l => l.LineTotal));
    }

    public async Task<ServiceResult<CartResponse>> AddItemAsync(int userId, AddCartItemRequest req, CancellationToken ct)
    {
        var product = await _repo.GetProductAsync(req.ProductId, ct);
        if (product is null)
            return ServiceResult<CartResponse>.Fail(ResultStatus.NotFound, "Sản phẩm không tồn tại");

        var existing = await _repo.GetItemAsync(userId, req.ProductId, ct);
        var newQty = (existing?.Quantity ?? 0) + req.Quantity;    // đã có trong giỏ thì dồn số lượng

        if (newQty > MaxQuantityPerItem)
            return ServiceResult<CartResponse>.Fail(ResultStatus.Invalid,
                $"Mỗi sản phẩm tối đa {MaxQuantityPerItem} trong giỏ");

        // Kiểm tra kho chỉ để báo sớm; lúc đặt hàng sẽ kiểm tra lại lần nữa cho chắc
        if (newQty > product.Stock)
            return ServiceResult<CartResponse>.Fail(ResultStatus.Invalid, $"Chỉ còn {product.Stock} sản phẩm trong kho");

        if (existing is null)
        {
            if (await _repo.CountItemsAsync(userId, ct) >= MaxDistinctItems)
                return ServiceResult<CartResponse>.Fail(ResultStatus.Invalid,
                    $"Giỏ hàng tối đa {MaxDistinctItems} loại sản phẩm");

            await _repo.AddAsync(new CartItem { UserId = userId, ProductId = req.ProductId, Quantity = newQty }, ct);
        }
        else
        {
            existing.Quantity = newQty;
        }

        try
        {
            await _repo.SaveAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Hai request cùng thêm 1 sản phẩm một lúc: chỉ 1 cái thắng (nhờ unique index)
            return ServiceResult<CartResponse>.Fail(ResultStatus.Conflict, "Giỏ hàng vừa thay đổi, vui lòng thử lại");
        }

        return ServiceResult<CartResponse>.Success(await GetAsync(userId, ct));
    }

    public async Task<ServiceResult<CartResponse>> UpdateItemAsync(int userId, int productId, UpdateCartItemRequest req, CancellationToken ct)
    {
        var item = await _repo.GetItemAsync(userId, productId, ct);
        if (item is null)
            return ServiceResult<CartResponse>.Fail(ResultStatus.NotFound, "Sản phẩm không có trong giỏ");

        var product = await _repo.GetProductAsync(productId, ct);
        if (product is null)    // sản phẩm đã bị xóa mềm
            return ServiceResult<CartResponse>.Fail(ResultStatus.NotFound, "Sản phẩm không còn bán");

        if (req.Quantity > product.Stock)
            return ServiceResult<CartResponse>.Fail(ResultStatus.Invalid, $"Chỉ còn {product.Stock} sản phẩm trong kho");

        item.Quantity = req.Quantity;                 // sửa = ĐẶT số lượng mới (không cộng dồn)
        await _repo.SaveAsync(ct);
        return ServiceResult<CartResponse>.Success(await GetAsync(userId, ct));
    }

    public async Task<ServiceResult<bool>> RemoveItemAsync(int userId, int productId, CancellationToken ct)
    {
        var item = await _repo.GetItemAsync(userId, productId, ct);
        if (item is null)
            return ServiceResult<bool>.Fail(ResultStatus.NotFound, "Sản phẩm không có trong giỏ");

        _repo.Remove(item);
        await _repo.SaveAsync(ct);
        return ServiceResult<bool>.Success(true);
    }

    public Task ClearAsync(int userId, CancellationToken ct) => _repo.ClearAsync(userId, ct);
}