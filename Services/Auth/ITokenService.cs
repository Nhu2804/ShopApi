using ShopApi.B2.Models;

namespace ShopApi.B2.Services;

public interface ITokenService
{
    AuthResponse CreateToken(User user);
}