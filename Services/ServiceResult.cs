namespace ShopApi.B2.Services;

public enum ResultStatus { Ok, NotFound, Invalid, Conflict, Unauthorized }

// Service KHÔNG biết HTTP, nên báo kết quả bằng kiểu này thay vì Results.NotFound()
public record ServiceResult<T>(ResultStatus Status, T? Value = default, string? Error = null)
{
    public bool IsSuccess => Status == ResultStatus.Ok;

    public static ServiceResult<T> Success(T value) => new(ResultStatus.Ok, value);
    public static ServiceResult<T> Fail(ResultStatus status, string error) => new(status, default, error);
}