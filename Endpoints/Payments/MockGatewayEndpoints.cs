using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using ShopApi.B2.Models;
using ShopApi.B2.Services;
using static ShopApi.B2.Endpoints.ResultMapper;

namespace ShopApi.B2.Endpoints;

// Dữ liệu để giả lập "khách đã thanh toán xong ở cổng"
public record SimulatePaymentRequest(
    [Required(ErrorMessage = "PaymentRequestUrl là bắt buộc")] string PaymentRequestUrl, 
    bool Success = true,                                                        // true = khách trả thành công, false = khách hủy
    long? OverrideAmount = null,                                                // TEST: cổng báo số tiền khác (đã ký) -> "Số tiền không khớp"
    bool TamperAfterSigning = false);                                           // TEST: sửa dữ liệu SAU khi ký -> "Chữ ký không hợp lệ"

// CỔNG THANH TOÁN GIẢ LẬP: Nó KHÔNG đụng vào đơn hàng: chỉ tạo kết quả có chữ ký rồi đưa cho PaymentService xử lý
public static class MockGatewayEndpoints
{
    public static void MapMockGatewayEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/mock-gateway/vnpay").WithTags("Mock Gateway (chỉ Development)");

        api.MapPost("/simulate", async (SimulatePaymentRequest req, IOptions<VnPayOptions> opts,
                                        IPaymentService svc, CancellationToken ct) =>
        {
            var secret = opts.Value.HashSecret;

            // 1. Đọc yêu cầu thanh toán mà cửa hàng đã tạo
            if (!Uri.TryCreate(req.PaymentRequestUrl, UriKind.Absolute, out var uri))
                return Results.Problem(statusCode: 400, title: "PaymentRequestUrl không phải địa chỉ hợp lệ");

            var incoming = QueryHelpers.ParseQuery(uri.Query)
                .ToDictionary(q => q.Key, q => q.Value.ToString());

            // 2. Cổng kiểm tra chữ ký (đúng là yêu cầu do cửa hàng ký)
            if (!VnPaySigner.VerifyQuery(incoming, secret, out var data))
                return Results.Problem(statusCode: 400, title: "Yêu cầu thanh toán sai chữ ký");

            if (!data.TryGetValue("vnp_TxnRef", out var txnRef) ||
                !data.TryGetValue("vnp_Amount", out var amount))
                return Results.Problem(statusCode: 400, title: "Yêu cầu thiếu mã giao dịch hoặc số tiền");

            if (data.TryGetValue("vnp_ExpireDate", out var expireText))
            {
                if (!VnPaySigner.TryParseVnpDate(expireText, out var expireUtc))
                    return Results.Problem(statusCode: 400, title: "vnp_ExpireDate không hợp lệ");
                if (expireUtc <= DateTime.UtcNow)
                    return Results.Problem(statusCode: 400, title: "Yêu cầu thanh toán đã hết hạn");
            }

            // 3. Cổng tạo kết quả thanh toán ("00" = thành công, "24" = khách hủy)
            var result = new Dictionary<string, string>
            {
                ["vnp_TxnRef"] = txnRef,
                ["vnp_Amount"] = req.OverrideAmount?.ToString(CultureInfo.InvariantCulture) ?? amount,
                ["vnp_ResponseCode"] = req.Success ? "00" : "24"
            };

            // 4. Cổng KÝ kết quả bằng khóa bí mật
            var callback = new Dictionary<string, string>(result)
            {
                ["vnp_SecureHash"] = VnPaySigner.Sign(VnPaySigner.BuildQuery(result), secret)
            };

            // TEST: người khác sửa số tiền sau khi cổng đã ký
            if (req.TamperAfterSigning)
                callback["vnp_Amount"] = "100";

            // 5. "Gọi về" cửa hàng: dùng đúng hàm xử lý callback thật
            return ToHttp(await svc.HandleCallbackAsync(callback, ct));
        });
    }
}