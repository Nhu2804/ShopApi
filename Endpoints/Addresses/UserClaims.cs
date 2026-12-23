using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace ShopApi.B2.Endpoints;

public static class UserClaims
{
    // UserId luôn lấy từ token, KHÔNG nhận từ client
    public static bool TryGetUserId(ClaimsPrincipal user, out int userId)
    {
        var raw = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out userId);
    }
}