using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.EntityFrameworkCore;   
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using ShopApi.B2.Data;                   
using ShopApi.B2.Endpoints;
using ShopApi.B2.Middleware;
using ShopApi.B2.Models;
using ShopApi.B2.Repositories;
using ShopApi.B2.Services;
using ShopApi.B2.Workers;
using System.Text;
Console.OutputEncoding = System.Text.Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

// ===== ĐĂNG KÝ (trước Build) =====
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Dán JWT token vào ô bên dưới"
    });

    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});
builder.Services.Configure<PagingOptions>(builder.Configuration.GetSection("Paging"));

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<IProductRepository, EfProductRepository>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICategoryRepository, EfCategoryRepository>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IOrderRepository, EfOrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IRefreshTokenRepository, EfRefreshTokenRepository>();
builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();
builder.Services.AddScoped<IAddressRepository, EfAddressRepository>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<ICartRepository, EfCartRepository>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IReportRepository, EfReportRepository>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IPaymentRepository, EfPaymentRepository>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IReviewRepository, EfReviewRepository>();
builder.Services.AddScoped<IReviewService, ReviewService>();

// Cấu hình thanh toán: bắt buộc có khóa bí mật >= 32 ký tự, thiếu thì app không khởi động
builder.Services.AddOptions<VnPayOptions>()
    .Bind(builder.Configuration.GetSection("Payment:VnPay"))
    .Validate(o => !string.IsNullOrEmpty(o.HashSecret) && o.HashSecret.Length >= 32,
              "Payment:VnPay:HashSecret phải có ít nhất 32 ký tự")
    .ValidateOnStart();

builder.Services.AddOptions<OrderExpirationOptions>()
    .Bind(builder.Configuration.GetSection("OrderExpiration"))
    .Validate(o => o.VnPayTimeoutMinutes is >= 0 and <= 1440, "VnPayTimeoutMinutes phải từ 0 đến 1440")
    .Validate(o => o.ScanIntervalSeconds >= 1, "ScanIntervalSeconds phải lớn hơn 0")
    .ValidateOnStart();

builder.Services.AddHostedService<OrderExpirationWorker>();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();   // đăng ký bộ xử lý lỗi
builder.Services.AddProblemDetails();                             // bật định dạng ProblemDetails
builder.Services.AddValidation();                                 // bật tự động kiểm tra attribute cho Minimal API (.NET 10)

// Authentication: cách kiểm tra token
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateLifetime = true,                       // token hết hạn thì từ chối
            ValidateIssuerSigningKey = true,               // kiểm tra chữ ký
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!)),
            ClockSkew = TimeSpan.Zero                      
        };
    });

// Authorization: luật ai được làm gì
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("AdminOnly", p => p.RequireRole("Admin"));
});

// CORS: cho frontend ở địa chỉ này gọi API
builder.Services.AddCors(o => o.AddPolicy("Frontend", p =>
    p.WithOrigins("http://localhost:3000", "http://localhost:5173")   // đổi theo frontend 
     .AllowAnyHeader()
     .AllowAnyMethod()));


var app = builder.Build();

// ===== SỬ DỤNG (sau Build) =====
if (app.Environment.IsDevelopment())      // chỉ bật Swagger khi phát triển
{
    app.UseSwagger();
    app.UseSwaggerUI();
}


// ===== SỬ DỤNG: THỨ TỰ RẤT QUAN TRỌNG =====
app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseAuthentication();     
app.UseAuthorization();     
app.MapProductEndpoints();
app.MapCategoryEndpoints();
app.MapAuthEndpoints();
app.MapOrderEndpoints();
app.MapAddressEndpoints();
app.MapCartEndpoints();
app.MapReportEndpoints();
app.MapPaymentEndpoints();
if (app.Environment.IsDevelopment())
    app.MapMockGatewayEndpoints();
app.MapReviewEndpoints();
app.UseExceptionHandler();    
app.UseStatusCodePages();     
app.MapRefreshEndpoints();
await app.SeedAdminAsync();

app.Run();

public partial class Program { }          // để test sau này


// Models: Định nghĩa cấu trúc dữ liệu 
// Data: Quản lý kết nối và ánh xạ dữ liệu giữa C# với Database thông qua EF Core.
// Repositories: Truy vấn và thao tác dữ liệu trong Database (CRUD).
// Services: Xử lý nghiệp vụ, kiểm tra dữ liệu và gọi Repository.
// Endpoints: Nhận HTTP Request, gọi Service và trả HTTP Response.
// Program.cs: Khởi tạo ứng dụng, đăng ký Dependency Injection và cấu hình Middleware, Endpoints.
// appsettings.json: Lưu cấu hình ứng dụng.