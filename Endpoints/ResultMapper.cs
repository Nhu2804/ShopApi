using ShopApi.B2.Services;

namespace ShopApi.B2.Endpoints;

public static class ResultMapper
{
    // Chỗ DUY NHẤT đổi "kết quả của service" thành "mã trạng thái HTTP"
    public static IResult ToHttp<T>(ServiceResult<T> r) => r.Status switch
    {
        ResultStatus.Ok => Results.Ok(r.Value),
        ResultStatus.NotFound => Results.Problem(
            title: "Không tìm thấy", detail: r.Error, statusCode: StatusCodes.Status404NotFound),
        ResultStatus.Invalid => Results.Problem(
            title: "Dữ liệu không hợp lệ", detail: r.Error, statusCode: StatusCodes.Status400BadRequest),
        ResultStatus.Conflict => Results.Problem(
            title: "Xung đột dữ liệu", detail: r.Error, statusCode: StatusCodes.Status409Conflict),
        ResultStatus.Unauthorized => Results.Problem(
            title: "Chưa xác thực", detail: r.Error, statusCode: StatusCodes.Status401Unauthorized),
        _ => Results.Problem(title: "Lỗi hệ thống", statusCode: StatusCodes.Status500InternalServerError)
    };
}