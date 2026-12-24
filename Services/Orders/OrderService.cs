using ShopApi.B2.Models;
using ShopApi.B2.Repositories;
using Microsoft.Extensions.Options;

namespace ShopApi.B2.Services;

public class OrderService : IOrderService
{
    private const decimal FixedShippingFee = 30_000m;     // phí ship cố định (sau này tính theo khu vực)

    private readonly IOrderRepository _repo;
    private readonly ICartRepository _cart;
    private readonly IAddressRepository _addresses;
    private readonly PagingOptions _paging;
    private readonly ILogger<OrderService> _log;
    private readonly OrderExpirationOptions _expiration;

    public OrderService(IOrderRepository repo, ICartRepository cart, IAddressRepository addresses,
                        IOptions<PagingOptions> paging, ILogger<OrderService> log, IOptions<OrderExpirationOptions> expiration)
    {
        _repo = repo;
        _cart = cart;
        _addresses = addresses;
        _paging = paging.Value;
        _log = log;
        _expiration = expiration.Value;
    }

    // "Một dòng cần mua": sản phẩm nào, bao nhiêu (dùng chung cho mua ngay và checkout)
    private sealed record OrderLine(int ProductId, int Quantity);

    // ===== MUA NGAY: client gửi danh sách món + địa chỉ =====
    public async Task<ServiceResult<OrderResponse>> CreateAsync(int userId, CreateOrderRequest req, CancellationToken ct)
    {
        if (req.Items is null || req.Items.Count == 0)
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Invalid, "Đơn hàng phải có ít nhất 1 sản phẩm");
        if (req.Items.Any(i => i.Quantity <= 0))
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Invalid, "Quantity phải lớn hơn 0");

        // Gộp các dòng trùng ProductId
        var lines = req.Items
            .GroupBy(i => i.ProductId)
            .Select(g => new OrderLine(g.Key, g.Sum(x => x.Quantity)))
            .ToList();

        return await PlaceOrderAsync(userId, lines, req.AddressId, req.PaymentMethod, clearCart: false, ct);
    }

    // ===== ĐẶT HÀNG TỪ GIỎ =====
    public async Task<ServiceResult<OrderResponse>> CheckoutAsync(int userId, CheckoutRequest req, CancellationToken ct)
    {
        var cartItems = await _cart.GetByUserAsync(userId, ct);
        if (cartItems.Count == 0)
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Invalid, "Giỏ hàng trống");

        var lines = cartItems.Select(i => new OrderLine(i.ProductId, i.Quantity)).ToList();

        return await PlaceOrderAsync(userId, lines, req.AddressId, req.PaymentMethod, clearCart: true, ct);
    }

    // ===== LOGIC TẠO ĐƠN DÙNG CHUNG: kiểm tra, trừ kho, chốt giá, sao chép địa chỉ, (xóa giỏ) =====
    private async Task<ServiceResult<OrderResponse>> PlaceOrderAsync(
        int userId, List<OrderLine> lines, int addressId, string? paymentMethodText, bool clearCart, CancellationToken ct)
    {
        // 1. Hình thức thanh toán (hiện chỉ có COD; không nhập thì mặc định COD)
        var method = PaymentMethod.COD;
        if (!string.IsNullOrWhiteSpace(paymentMethodText) &&
            (int.TryParse(paymentMethodText, out _) ||
             !Enum.TryParse(paymentMethodText, ignoreCase: true, out method) ||
             !Enum.IsDefined(method)))
        {
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Invalid,
                "Hình thức thanh toán không hợp lệ. Chỉ nhận: COD, VNPAY");
        }

        // 2. Địa chỉ phải là của chính người đặt (của người khác hoặc không có: NotFound)
        var addresses = await _addresses.GetByUserAsync(userId, ct);
        var address = addresses.FirstOrDefault(a => a.Id == addressId);
        if (address is null)
            return ServiceResult<OrderResponse>.Fail(ResultStatus.NotFound, "Địa chỉ giao hàng không tồn tại");

        // 3. Nạp sản phẩm (CÓ theo dõi để trừ kho)
        var products = (await _repo.GetProductsForUpdateAsync(lines.Select(l => l.ProductId).ToList(), ct))
            .ToDictionary(p => p.Id);

        // Lượt 1: chỉ kiểm tra, chưa sửa gì
        foreach (var line in lines)
        {
            if (!products.TryGetValue(line.ProductId, out var product))
                return ServiceResult<OrderResponse>.Fail(ResultStatus.Invalid, $"Sản phẩm {line.ProductId} không tồn tại");
            if (product.Stock < line.Quantity)
                return ServiceResult<OrderResponse>.Fail(ResultStatus.Conflict,
                    $"Sản phẩm '{product.Name}' chỉ còn {product.Stock}");
        }

        var now = DateTime.UtcNow;      // nếu hàm đã có biến tên now thì dùng lại

        // Lượt 2: trừ kho và dựng đơn
        var order = new Order
        {
            UserId = userId,
            CreatedAt = now,
            Status = OrderStatus.Pending,
            PaymentMethod = method,
            ShippingFee = FixedShippingFee,

            // SAO CHÉP địa chỉ vào đơn (không chỉ lưu AddressId)
            ShipName = address.RecipientName,
            ShipPhone = address.Phone,
            ShipStreet = address.Street,
            ShipWard = address.Ward,
            ShipDistrict = address.District,
            ShipCity = address.City,

            PaymentExpiresAt = method == PaymentMethod.VNPAY && _expiration.VnPayTimeoutMinutes > 0
                ? now.AddMinutes(_expiration.VnPayTimeoutMinutes)
                : null,
        };

        foreach (var line in lines)
        {
            var product = products[line.ProductId];
            product.Stock -= line.Quantity;          // EF đang theo dõi nên tự thành UPDATE
            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                Product = product,
                Quantity = line.Quantity,
                UnitPrice = product.Price            // chốt giá tại thời điểm đặt
            });
        }
        order.TotalAmount = order.Items.Sum(i => i.UnitPrice * i.Quantity) + order.ShippingFee;

        // 4. Lưu tất cả trong một transaction (clearCart: xóa giỏ cùng lúc)
        var created = await _repo.CreateAsync(order, clearCart ? userId : null, ct);
        if (created is null)
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Conflict, "Kho vừa thay đổi, vui lòng thử lại");

        _log.LogInformation("User {UserId} đã tạo đơn {OrderId}, tổng {Total}, từ giỏ: {FromCart}",
            userId, created.Id, created.TotalAmount, clearCart);
        return ServiceResult<OrderResponse>.Success(ToResponse(created));
    }

    public async Task<ServiceResult<OrderResponse>> GetByIdAsync(int userId, int id, CancellationToken ct)
    {
        var order = await _repo.GetByIdAsync(id, userId, ct);     // đơn của người khác -> null -> NotFound
        return order is null
            ? ServiceResult<OrderResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy đơn hàng")
            : ServiceResult<OrderResponse>.Success(ToResponse(order));
    }

    public async Task<PagedResult<OrderResponse>> GetMineAsync(int userId, int? page, int? size, CancellationToken ct)
    {
        var (p, s) = PagingHelper.Normalize(page, size, _paging);
        var (orders, total) = await _repo.GetByUserAsync(userId, p, s, ct);
        return new PagedResult<OrderResponse>(orders.Select(ToResponse).ToList(), p, s, total);
    }

    // Dành cho Admin: xem tất cả đơn, hoặc chỉ đơn của một người nếu có userId
    public async Task<PagedResult<OrderResponse>> GetAllAsync(int? userId, int? page, int? size, CancellationToken ct)
    {
        var (p, s) = PagingHelper.Normalize(page, size, _paging);
        var (orders, total) = await _repo.GetAllAsync(userId, p, s, ct);
        return new PagedResult<OrderResponse>(orders.Select(ToResponse).ToList(), p, s, total);
    }

    private static OrderResponse ToResponse(Order o) => new(
        o.Id, o.CreatedAt, o.Status.ToString(), o.PaymentMethod.ToString(),
        o.ShippingFee, o.TotalAmount,
        o.TrackingCode, o.ShippedAt, o.DeliveredAt,
        new ShippingAddressResponse(o.ShipName, o.ShipPhone, o.ShipStreet, o.ShipWard, o.ShipDistrict, o.ShipCity),
        o.Items.Select(i => new OrderItemResponse(i.ProductId, i.Product?.Name, i.Quantity, i.UnitPrice)).ToList(),
        o.PaymentExpiresAt, o.CancelledAt, o.CancelReason);

    // Hoàn kho: cộng lại số lượng của từng dòng (dùng chung cho Admin hủy và User hủy)
    private static void Restock(Order order)
    {
        foreach (var item in order.Items)
        {
            if (item.Product is not null)
                item.Product.Stock += item.Quantity;
        }
    }

    // Mã vận đơn nội bộ, ví dụ SHOP-20261207-0012: ngày giao + id đơn (id là duy nhất nên mã không bao giờ trùng)
    private static string GenerateTrackingCode(int orderId, DateTime now)
        => $"SHOP-{now:yyyyMMdd}-{orderId:D4}";

    // Bảng luật: từ trạng thái nào được chuyển sang trạng thái nào
    private static readonly Dictionary<OrderStatus, OrderStatus[]> AllowedTransitions = new()
    {
        [OrderStatus.Pending] = new[] { OrderStatus.Paid, OrderStatus.Cancelled },
        [OrderStatus.Paid] = new[] { OrderStatus.Shipped, OrderStatus.Cancelled },
        [OrderStatus.Shipped] = new[] { OrderStatus.Delivered },   // đã giao đi thì không hủy nữa
        [OrderStatus.Delivered] = Array.Empty<OrderStatus>(),      // điểm cuối
        [OrderStatus.Cancelled] = Array.Empty<OrderStatus>()       // điểm cuối
    };

    // Luật chuyển trạng thái, có tính đến hình thức thanh toán
    private static bool IsAllowedTransition(Order order, OrderStatus next)
    {
        // Đơn COD thu tiền mặt khi giao hàng: từ Pending đi thẳng sang Shipped (không có bước Paid)
        if (order.PaymentMethod == PaymentMethod.COD && order.Status == OrderStatus.Pending)
            return next is OrderStatus.Shipped or OrderStatus.Cancelled;

        return AllowedTransitions[order.Status].Contains(next);
    }

    // User tự hủy đơn của MÌNH khi chưa giao đi: Pending, hoặc Paid (đã trả tiền online)
    public async Task<ServiceResult<OrderResponse>> CancelMineAsync(int userId, int id, CancellationToken ct)
    {
        var order = await _repo.GetForUpdateAsync(id, ct);

        // Không có đơn, hoặc đơn của người khác: cùng trả NotFound (không để lộ đơn có tồn tại)
        if (order is null || order.UserId != userId)
            return ServiceResult<OrderResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy đơn hàng");

        // Đã giao đi (Shipped), đã giao xong hoặc đã hủy thì không hủy được nữa
        if (order.Status != OrderStatus.Pending && order.Status != OrderStatus.Paid)
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Conflict,
                $"Không thể hủy đơn đang ở trạng thái {order.Status}. Vui lòng liên hệ cửa hàng");

        // Đơn đã trả tiền online mà bị hủy: ghi nhận cần hoàn tiền 
        if (order.Status == OrderStatus.Paid && order.PaymentMethod == PaymentMethod.VNPAY)
            await _repo.MarkSuccessfulPaymentsForRefundAsync(order.Id, ct);

        Restock(order);
        order.CancelledAt = DateTime.UtcNow;
        order.CancelReason = CancelReasons.Customer;
        order.Status = OrderStatus.Cancelled; 

        // Hủy đơn, hoàn kho và đánh dấu hoàn tiền lưu trong MỘT transaction.
        if (!await _repo.SaveAsync(ct))
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Conflict, "Đơn vừa bị thay đổi, vui lòng thử lại");

        _log.LogInformation("User {UserId} đã hủy đơn {OrderId}", userId, id);
        return ServiceResult<OrderResponse>.Success(ToResponse(order));
    }

    // Admin đổi trạng thái đơn
    public async Task<ServiceResult<OrderResponse>> UpdateStatusAsync(int id, UpdateOrderStatusRequest req, CancellationToken ct)
    {
        // 1. Đổi chữ thành enum; từ chối chữ lạ và số
        if (int.TryParse(req.Status, out _) ||
            !Enum.TryParse<OrderStatus>(req.Status, ignoreCase: true, out var newStatus) ||
            !Enum.IsDefined(newStatus))
        {
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Invalid,
                "Status không hợp lệ. Chỉ nhận: Pending, Shipped, Delivered, Cancelled");
        }

        // 2. Tìm đơn
        var order = await _repo.GetForUpdateAsync(id, ct);
        if (order is null)
            return ServiceResult<OrderResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy đơn hàng");

        // 3. Chuyển trạng thái có hợp lệ không
        if (order.Status == newStatus)
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Conflict, $"Đơn đã ở trạng thái {newStatus}");

        // COD thu tiền khi giao hàng nên không có bước Paid
        if (order.PaymentMethod == PaymentMethod.COD && order.Status == OrderStatus.Pending && newStatus == OrderStatus.Paid)
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Conflict,
                "Đơn COD thu tiền khi giao hàng, không có bước Paid. Hãy chuyển thẳng sang Shipped");

        if (!IsAllowedTransition(order, newStatus))
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Conflict,
                $"Không thể chuyển từ {order.Status} sang {newStatus}");

        // Đơn thanh toán online chỉ thành Paid khi cổng thanh toán xác nhận, Admin không bấm tay được
        if (newStatus == OrderStatus.Paid && order.PaymentMethod == PaymentMethod.VNPAY)
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Conflict,
                "Đơn thanh toán VNPAY chỉ chuyển sang Paid khi cổng thanh toán xác nhận");


        // 4. Áp dụng thay đổi theo từng trạng thái
        var now = DateTime.UtcNow;
        switch (newStatus)
        {
            case OrderStatus.Cancelled:
                Restock(order);                       // hoàn kho
                order.CancelledAt = now;                     
                order.CancelReason = CancelReasons.Admin;
                // Đơn đã trả tiền online mà bị hủy: ghi nhận cần hoàn tiền (order.Status lúc này vẫn là trạng thái cũ)
                if (order.Status == OrderStatus.Paid && order.PaymentMethod == PaymentMethod.VNPAY)
                    await _repo.MarkSuccessfulPaymentsForRefundAsync(order.Id, ct);
                break;
            case OrderStatus.Shipped:         
                order.TrackingCode = GenerateTrackingCode(order.Id, now);   // luôn tự sinh
                order.ShippedAt = now;
                break;
            case OrderStatus.Delivered:
                order.DeliveredAt = now;
                break;
        }

        var oldStatus = order.Status;
        order.Status = newStatus;

        // Lưu đơn + kho trong một transaction; false = có người sửa trước
        if (!await _repo.SaveAsync(ct))
            return ServiceResult<OrderResponse>.Fail(ResultStatus.Conflict, "Đơn vừa bị thay đổi, vui lòng thử lại");

        _log.LogInformation("Đơn {OrderId} chuyển từ {Old} sang {New}", id, oldStatus, newStatus);
        return ServiceResult<OrderResponse>.Success(ToResponse(order));
    }

    // Tác vụ nền gọi: hủy MỘT đơn VNPAY quá hạn chưa thanh toán. true = đã hủy
    public async Task<bool> ExpirePendingVnPayOrderAsync(int orderId, DateTime nowUtc, CancellationToken ct)
    {
        var order = await _repo.GetForUpdateAsync(orderId, ct);

        // Kiểm tra lại: trong lúc chờ, đơn có thể đã được thanh toán hoặc hủy
        if (order is null
            || order.PaymentMethod != PaymentMethod.VNPAY
            || order.Status != OrderStatus.Pending
            || order.PaymentExpiresAt is null
            || order.PaymentExpiresAt > nowUtc)
            return false;

        Restock(order);                          // hoàn kho 
        order.CancelledAt = nowUtc;
        order.CancelReason = CancelReasons.PaymentExpired;
        order.Status = OrderStatus.Cancelled;

        // Khách vừa thanh toán cùng lúc: concurrency token trên Status chặn, đơn giữ nguyên
        if (!await _repo.SaveAsync(ct))
            return false;

        _log.LogInformation("Đã tự động hủy đơn VNPAY quá hạn thanh toán {OrderId}", orderId);
        return true;
    }
}