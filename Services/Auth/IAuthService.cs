using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface IAuthService
{
    Task<ServiceResult<AuthTokens>> RegisterAsync(RegisterRequest req, CancellationToken ct);
    Task<ServiceResult<AuthTokens>> LoginAsync(LoginRequest req, CancellationToken ct);
}