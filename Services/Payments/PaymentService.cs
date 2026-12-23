using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using ShopApi.B2.Models;
using ShopApi.B2.Repositories;

namespace ShopApi.B2.Services;

public class PaymentService : IPaymentService
{
    // Mã phản hồi mà cổng giả định nghĩa: 00 = thành công, 24 = khách hủy. Mã khác bị từ chối
    private static readonly HashSet<string> KnownResponseCodes = new() { "00", "24" };

    private readonly IPaymentRepository _repo;
    private readonly VnPayOptions _opts;
    private readonly ILogger<PaymentService> _log;

    public PaymentService(IPaymentRepository repo, IOptions<VnPayOptions> opts, ILogger<PaymentService> log)
    {
        _repo = repo;
        _opts = opts.Value;
        _log = log;
    }

    // ===== TẠO YÊU CẦU THANH TOÁN cho đơn của chính mình =====
    public async Task<ServiceResult<PaymentUrlResponse>> CreatePaymentUrlAsync(
        int userId, int orderId, string baseUrl, CancellationToken ct)
    {
        var order = await _repo.GetOrderAsync(orderId, ct);

        // Không có đơn, hoặc đơn của người khác: cùng trả NotFound
        if (order is null || order.UserId != userId)
            return ServiceResult<PaymentUrlResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy đơn hàng");

        if (order.PaymentMethod != PaymentMethod.VNPAY)
            return ServiceResult<PaymentUrlResponse>.Fail(ResultStatus.Invalid, "Đơn này không thanh toán online");

        if (order.Status != OrderStatus.Pending)
            return ServiceResult<PaymentUrlResponse>.Fail(ResultStatus.Conflict,
                $"Đơn đang ở trạng thái {order.Status}, không thể thanh toán");

        // Đơn đã quá hạn thanh toán (có thể chưa kịp được tác vụ nền hủy)
        if (order.PaymentExpiresAt is DateTime deadline && deadline <= DateTime.UtcNow)
            return ServiceResult<PaymentUrlResponse>.Fail(ResultStatus.Conflict, "Đơn hàng đã hết hạn thanh toán");

        // Mỗi lần thanh toán là một giao dịch mới (thất bại thì thử lại bằng giao dịch khác)
        var tx = new PaymentTransaction
        {
            OrderId = order.Id,
            TxnRef = $"ORD{order.Id}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(6))}",
            Amount = order.TotalAmount,          // số tiền lấy từ DB, không nhận từ client
            Status = PaymentTransactionStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        await _repo.AddTransactionAsync(tx, ct);
        await _repo.SaveAsync(ct);

        // Tham số gửi sang cổng, ký bằng khóa bí mật (cổng cũng biết khóa này để kiểm tra)
        var parameters = new Dictionary<string, string>
        {
            ["vnp_TxnRef"] = tx.TxnRef,
            ["vnp_Amount"] = ToVnpAmount(tx.Amount).ToString(CultureInfo.InvariantCulture),
            ["vnp_OrderInfo"] = $"Thanh toan don hang {order.Id}"
        };

        // Hạn thanh toán nằm trong dữ liệu được ký: kẻ gian không sửa được
        if (order.PaymentExpiresAt is DateTime expiresAt)
            parameters["vnp_ExpireDate"] = VnPaySigner.ToVnpDate(expiresAt);

        var query = VnPaySigner.BuildQuery(parameters);
        var hash = VnPaySigner.Sign(query, _opts.HashSecret);
        var url = $"{baseUrl}/mock-gateway/vnpay/simulate?{query}&vnp_SecureHash={hash}";

        _log.LogInformation("Tạo giao dịch {TxnRef} cho đơn {OrderId}, số tiền {Amount}", tx.TxnRef, order.Id, tx.Amount);
        return ServiceResult<PaymentUrlResponse>.Success(new PaymentUrlResponse(url, tx.TxnRef, tx.Amount));
    }

    // ===== XỬ LÝ CALLBACK từ cổng thanh toán =====
    public async Task<ServiceResult<PaymentResultResponse>> HandleCallbackAsync(
        IDictionary<string, string> query, CancellationToken ct)
    {
        // 1. Chữ ký TRƯỚC TIÊN: sai thì không tin bất kỳ dữ liệu nào
        if (!VnPaySigner.VerifyQuery(query, _opts.HashSecret, out var data))
        {
            _log.LogWarning("Callback thanh toán có chữ ký không hợp lệ hoặc thiếu");
            return ServiceResult<PaymentResultResponse>.Fail(ResultStatus.Invalid, "Chữ ký không hợp lệ");
        }

        data.TryGetValue("vnp_TxnRef", out var txnRef);
        data.TryGetValue("vnp_ResponseCode", out var responseCode);
        data.TryGetValue("vnp_Amount", out var amountText);

        // 2. Dữ liệu bắt buộc phải đủ và hợp lệ
        if (string.IsNullOrEmpty(txnRef) ||
            !long.TryParse(amountText, NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
            return ServiceResult<PaymentResultResponse>.Fail(ResultStatus.Invalid, "Thiếu mã giao dịch hoặc số tiền");

        if (string.IsNullOrEmpty(responseCode) || !KnownResponseCodes.Contains(responseCode))
            return ServiceResult<PaymentResultResponse>.Fail(ResultStatus.Invalid, "Mã phản hồi không hợp lệ");

        // 3. Tìm giao dịch
        var tx = await _repo.GetTransactionByRefAsync(txnRef, ct);
        if (tx is null)
            return ServiceResult<PaymentResultResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy giao dịch");

        // 4. Số tiền phải khớp, KỂ CẢ khi giao dịch đã xử lý (callback gửi lại cũng phải đúng)
        if (amount != ToVnpAmount(tx.Amount))
        {
            _log.LogWarning("Giao dịch {TxnRef}: số tiền không khớp (cổng báo {Got}, cần {Expected})",
                txnRef, amount, ToVnpAmount(tx.Amount));
            return ServiceResult<PaymentResultResponse>.Fail(ResultStatus.Invalid, "Số tiền không khớp");
        }

        // 5. Chống xử lý lặp: giao dịch đã xong thì trả lại kết quả cũ, KHÔNG làm gì thêm
        if (tx.Status != PaymentTransactionStatus.Pending)
            return ServiceResult<PaymentResultResponse>.Success(new PaymentResultResponse(
                tx.OrderId, tx.Status == PaymentTransactionStatus.Success, "Giao dịch đã được xử lý trước đó"));

        // 6. Cập nhật trạng thái
        var order = await _repo.GetOrderAsync(tx.OrderId, ct);
        if (order is null)
            return ServiceResult<PaymentResultResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy đơn hàng");

        tx.GatewayResponseCode = responseCode;
        var success = responseCode == "00";
        var orderStillPending = order.Status == OrderStatus.Pending;

        if (success)
        {
            tx.PaidAt = DateTime.UtcNow;                    // tiền ĐÃ vào, luôn ghi nhận thời điểm
            if (orderStillPending)
            {
                tx.Status = PaymentTransactionStatus.Success;
                order.Status = OrderStatus.Paid;
            }
            else
            {
                // Đơn không còn Pending (ví dụ đã hủy): KHÔNG chuyển Paid, lưu lại để cửa hàng hoàn tiền
                tx.Status = PaymentTransactionStatus.NeedsRefund;
            }
        }
        else
        {
            tx.Status = PaymentTransactionStatus.Failed;    // đơn vẫn Pending, khách có thể thử lại
        }

        // Giao dịch + đơn lưu trong MỘT transaction. false = có xử lý khác chạy cùng lúc
        // (hai callback, hoặc khách vừa hủy đơn): cả hai thay đổi bị hủy, trả 409, thử lại sẽ thấy trạng thái mới
        if (!await _repo.SaveAsync(ct))
            return ServiceResult<PaymentResultResponse>.Fail(ResultStatus.Conflict,
                "Giao dịch đang được xử lý, vui lòng thử lại");

        if (tx.Status == PaymentTransactionStatus.NeedsRefund)
        {
            _log.LogWarning("Giao dịch {TxnRef} thành công nhưng đơn {OrderId} đang ở {Status}: CẦN HOÀN TIỀN",
                txnRef, order.Id, order.Status);
            return ServiceResult<PaymentResultResponse>.Fail(ResultStatus.Conflict,
                $"Đơn đang ở trạng thái {order.Status}, không thể ghi nhận thanh toán. Cửa hàng sẽ hoàn tiền");
        }

        _log.LogInformation("Giao dịch {TxnRef} đơn {OrderId}: {Result}", txnRef, order.Id, success ? "thành công" : "thất bại");
        return ServiceResult<PaymentResultResponse>.Success(new PaymentResultResponse(
            order.Id, success, success ? "Thanh toán thành công" : "Thanh toán không thành công"));
    }

    // VNPay quy định số tiền nhân 100 (không dùng số lẻ): 280.000đ -> 28000000
    private static long ToVnpAmount(decimal amount)
        => (long)Math.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);

    // Khách xem các lần thanh toán của đơn CỦA MÌNH
    public async Task<ServiceResult<List<MyPaymentResponse>>> ListMineAsync(int userId, int orderId, CancellationToken ct)
    {
        var order = await _repo.GetOrderAsync(orderId, ct);

        // Không có đơn, hoặc đơn của người khác: cùng trả NotFound
        if (order is null || order.UserId != userId)
            return ServiceResult<List<MyPaymentResponse>>.Fail(ResultStatus.NotFound, "Không tìm thấy đơn hàng");

        var items = await _repo.ListByOrderAsync(orderId, ct);

        return ServiceResult<List<MyPaymentResponse>>.Success(items
            .Select(t => new MyPaymentResponse(t.TxnRef, t.Amount, t.Status.ToString(), NoteFor(t.Status), t.CreatedAt, t.PaidAt))
            .ToList());
    }

    // Câu giải thích dễ hiểu cho khách
    private static string NoteFor(PaymentTransactionStatus status) => status switch
    {
        PaymentTransactionStatus.Pending => "Đang chờ thanh toán",
        PaymentTransactionStatus.Success => "Đã thanh toán thành công",
        PaymentTransactionStatus.Failed => "Thanh toán không thành công",
        PaymentTransactionStatus.NeedsRefund => "Đơn đã hủy, cửa hàng sẽ hoàn tiền cho bạn",
        _ => ""
    };

    // Admin xem giao dịch, lọc theo trạng thái (bỏ trống = xem tất cả)
    public async Task<ServiceResult<List<PaymentTransactionResponse>>> ListAsync(string? status, CancellationToken ct)
    {
        PaymentTransactionStatus? filter = null;

        if (!string.IsNullOrWhiteSpace(status))
        {
            // Từ chối số và chữ lạ
            if (int.TryParse(status, out _) ||
                !Enum.TryParse<PaymentTransactionStatus>(status, ignoreCase: true, out var parsed) ||
                !Enum.IsDefined(parsed))
            {
                return ServiceResult<List<PaymentTransactionResponse>>.Fail(ResultStatus.Invalid,
                    "Status không hợp lệ. Chỉ nhận: Pending, Success, Failed, NeedsRefund");
            }
            filter = parsed;
        }

        var items = await _repo.ListAsync(filter, ct);

        return ServiceResult<List<PaymentTransactionResponse>>.Success(items
            .Select(t => new PaymentTransactionResponse(
                t.Id, t.OrderId, t.TxnRef, t.Amount, t.Status.ToString(),
                t.GatewayResponseCode, t.CreatedAt, t.PaidAt))
            .ToList());
    }
}