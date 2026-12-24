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

        // Email đã tồn tại thì KHÔNG sửa gì (không nâng quyền, không đổi mật khẩu)
        if (user is not null)
        {
            if (user.Role != UserRoles.Admin)
                app.Logger.LogWarning(
                    "Email {Email} đã tồn tại với quyền {Role}, bỏ qua seed Admin. Hãy đổi Admin:Email trong cấu hình.",
                    email, user.Role);
            return;
        }

        // Chưa có thì tạo Admin mới
        db.Users.Add(new User
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = UserRoles.Admin
        });

        await db.SaveChangesAsync();
    }
}