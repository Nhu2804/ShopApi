using System.Security.Cryptography;
using System.Text;

namespace ShopApi.B2.Services;

// Chữ ký HMAC-SHA512: "con dấu" chứng minh dữ liệu do bên giữ khóa bí mật gửi và chưa bị sửa
public static class VnPaySigner
{
    private const string HashKey = "vnp_SecureHash";

    // Ghép tham số (sắp xếp theo tên) thành "a=1&b=2", giá trị được mã hóa URL
    public static string BuildQuery(IDictionary<string, string> parameters) =>
        string.Join("&", parameters
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));

    public static string Sign(string data, string secret)
    {
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
    }

    // Lấy các tham số vnp_* (trừ chữ ký) và kiểm tra chữ ký. Thiếu chữ ký cũng là không hợp lệ
    public static bool VerifyQuery(IDictionary<string, string> query, string secret, out Dictionary<string, string> data)
    {
        data = query
            .Where(q => q.Key.StartsWith("vnp_", StringComparison.Ordinal) && q.Key != HashKey)
            .ToDictionary(q => q.Key, q => q.Value);

        if (!query.TryGetValue(HashKey, out var signature) || string.IsNullOrWhiteSpace(signature))
            return false;

        var expected = Sign(BuildQuery(data), secret);

        // So sánh theo thời gian cố định (chống đoán chữ ký qua thời gian phản hồi)
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signature.Trim().ToLowerInvariant()));
    }

    // VNPay dùng giờ Việt Nam (UTC+7), định dạng yyyyMMddHHmmss
    public static string ToVnpDate(DateTime utc)
        => utc.AddHours(7).ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);

    public static bool TryParseVnpDate(string text, out DateTime utc)
    {
        if (DateTime.TryParseExact(text, "yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture,
                                   System.Globalization.DateTimeStyles.None, out var local))
        {
            utc = DateTime.SpecifyKind(local.AddHours(-7), DateTimeKind.Utc);
            return true;
        }
        utc = default;
        return false;
    }
}