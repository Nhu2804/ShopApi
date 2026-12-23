using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Models;
using ShopApi.B2.Constants;

namespace ShopApi.B2.Data;

public static class AdminSeeder
{
    public static async Task SeedAdminAsync(this WebApplication app)
    {
        // Lấy email/mật khẩu admin từ cấu hình (User Secrets / biến môi trường)
        var email = app.Configuration["Admin:Email"]?.Trim().ToLowerInvariant();
        var password = app.Configuration["Admin:Password"];

        // Chưa cấu hình thì bỏ qua, không lỗi
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return;

        // DbContext là Scoped nên phải tự tạo một scope khi chạy ngoài request
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user is null)
        {
            db.Users.Add(new User
            {
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                Role = UserRoles.Admin
            });
        }
        else if (user.Role != UserRoles.Admin)
        {
            user.Role = UserRoles.Admin;     // email đã đăng ký thường thì nâng lên Admin
        }
        else
        {
            return;                  // đã là Admin, không làm gì
        }

        await db.SaveChangesAsync();
    }
}