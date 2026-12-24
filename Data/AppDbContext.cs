using Microsoft.EntityFrameworkCore;
using ShopApi.B2.Models;

namespace ShopApi.B2.Data;

public class AppDbContext : DbContext
{
    // Options (loại database, chuỗi kết nối) được DI đưa vào
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // Mỗi DbSet là một bảng
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Order> Orders => Set<Order>();            
    public DbSet<OrderItem> OrderItems => Set<OrderItem>(); 
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<CartItem> CartItems => Set<CartItem>();     
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<Review> Reviews => Set<Review>(); 

    // Cấu hình chi tiết cho bảng và cột
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Category>(e =>                      
        {
            e.ToTable("Categories");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(100);
            e.HasData(
                new Category { Id = 1, Name = "Thời trang" },
                new Category { Id = 2, Name = "Phụ kiện" });
        });

        modelBuilder.Entity<Product>(e =>
        {
            e.ToTable("Products");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(200);   // NOT NULL, tối đa 200 ký tự
            e.Property(x => x.Price).HasConversion<double>();
            e.Property(x => x.Stock).IsConcurrencyToken();

            // Khai báo 
            e.HasOne(x => x.Category)
             .WithMany(c => c.Products)
             .HasForeignKey(x => x.CategoryId)
             .OnDelete(DeleteBehavior.Restrict);

            // Dữ liệu mẫu ban đầu, nằm trong migration
            e.HasData(
                new Product { Id = 1, Name = "Áo thun", Price = 150_000m, CategoryId = 1, Stock = 100 },
                new Product { Id = 2, Name = "Mũ", Price = 80_000m, CategoryId = 2, Stock = 100 },
                new Product { Id = 3, Name = "Giày", Price = 500_000m, CategoryId = 1, Stock = 100 });
        });

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();       
            e.Property(x => x.Email).IsRequired().HasMaxLength(200);
            e.Property(x => x.PasswordHash).IsRequired();
            e.Property(x => x.Role).IsRequired().HasMaxLength(20);
        });

        modelBuilder.Entity<Order>(e =>
        {
            e.ToTable("Orders");
            e.HasKey(x => x.Id);
            e.Property(x => x.TotalAmount).HasConversion<double>();              // SQLite không hỗ trợ decimal tốt, lưu dạng double
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();

            // Đơn hàng thuộc về một User. Restrict = không cho xóa User nếu còn đơn
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);

            // Một đơn có nhiều dòng. Cascade = xóa đơn thì xóa luôn các dòng của nó
            e.HasMany(x => x.Items).WithOne(i => i.Order).HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);

            e.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.ShippingFee).HasConversion<double>();   // SQLite: decimal lưu dạng double
            e.Property(x => x.ShipName).HasMaxLength(100);
            e.Property(x => x.ShipPhone).HasMaxLength(11);
            e.Property(x => x.ShipStreet).HasMaxLength(200);
            e.Property(x => x.ShipWard).HasMaxLength(100);
            e.Property(x => x.ShipDistrict).HasMaxLength(100);
            e.Property(x => x.ShipCity).HasMaxLength(100);
            e.Property(x => x.CreatedAt).HasConversion(
                v => v,
                v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

            e.Property(x => x.TrackingCode).HasMaxLength(50);

            // Đánh dấu các mốc thời gian là UTC để JSON trả về có chữ "Z" (client biết là giờ UTC)
            e.Property(x => x.CreatedAt).HasConversion(
                v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            e.Property(x => x.ShippedAt).HasConversion(
                v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
            e.Property(x => x.DeliveredAt).HasConversion(
                v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

            e.Property(x => x.PaymentExpiresAt).HasConversion(
                v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
            e.Property(x => x.CancelReason).HasMaxLength(200);
            e.Property(x => x.CancelledAt).HasConversion(
                v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
            e.HasIndex(x => new { x.PaymentMethod, x.Status, x.PaymentExpiresAt });   
        });

        modelBuilder.Entity<OrderItem>(e =>
        {
            e.ToTable("OrderItems");
            e.HasKey(x => x.Id);
            e.Property(x => x.UnitPrice).HasConversion<double>();   // giống Price: lưu dạng double cho SQLite

            // Mỗi dòng trỏ tới một sản phẩm. Restrict = không cho xóa sản phẩm đã từng được đặt
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.ToTable("RefreshTokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
            e.HasIndex(x => x.TokenHash).IsUnique();                        // tìm theo hash nhanh, không trùng

            // Hai request cùng dùng một token: chỉ một cái thu hồi thành công, cái kia bị báo xung đột (Concurrency)
            e.Property(x => x.RevokedAt).IsConcurrencyToken();

            // Xóa user thì xóa luôn refresh token của họ
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Product>().HasQueryFilter(p => !p.IsDeleted);
        modelBuilder.Entity<Category>().HasQueryFilter(c => !c.IsDeleted);

        modelBuilder.Entity<Address>(e =>
        {
            e.ToTable("Addresses");
            e.HasKey(x => x.Id);
            e.Property(a => a.RecipientName).HasMaxLength(100).IsRequired();
            e.Property(a => a.Phone).HasMaxLength(11).IsRequired();
            e.Property(a => a.Street).HasMaxLength(200).IsRequired();
            e.Property(a => a.Ward).HasMaxLength(100).IsRequired();
            e.Property(a => a.District).HasMaxLength(100).IsRequired();
            e.Property(a => a.City).HasMaxLength(100).IsRequired();
            e.HasIndex(a => a.UserId);
            e.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);   // Xóa User thì xóa luôn địa chỉ của họ
        });

        modelBuilder.Entity<CartItem>(e =>
        {
            e.ToTable("CartItems");
            e.HasKey(x => x.Id);

            // Mỗi người chỉ có 1 dòng cho mỗi sản phẩm (thêm lần nữa thì dồn số lượng)
            e.HasIndex(x => new { x.UserId, x.ProductId }).IsUnique();

            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PaymentTransaction>(e =>
        {
            e.ToTable("PaymentTransactions");
            e.HasKey(x => x.Id);
            e.Property(x => x.TxnRef).IsRequired().HasMaxLength(50);
            e.HasIndex(x => x.TxnRef).IsUnique();                       // mã giao dịch không trùng
            e.HasIndex(x => x.OrderId);
            e.Property(x => x.Amount).HasConversion<double>();          
                                                                        // Status là concurrency token: hai callback đến cùng lúc thì chỉ một cái xử lý được
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            e.Property(x => x.GatewayResponseCode).HasMaxLength(10);
            e.Property(x => x.CreatedAt).HasConversion(
                v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            e.Property(x => x.PaidAt).HasConversion(
                v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Review>(e =>
        {
            e.ToTable("Reviews");
            e.HasKey(x => x.Id);
            e.Property(x => x.Comment).HasMaxLength(1000);

            e.HasIndex(x => x.OrderItemId).IsUnique();
            e.HasIndex(x => new { x.ProductId, x.CreatedAt });     

            e.Property(x => x.CreatedAt).HasConversion(
                v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            e.Property(x => x.UpdatedAt).HasConversion(
                v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OrderItem>().WithMany().HasForeignKey(x => x.OrderItemId).OnDelete(DeleteBehavior.Restrict);
        });

        base.OnModelCreating(modelBuilder);
    }

    // Mọi lệnh Remove() của entity ISoftDeletable sẽ thành "đánh dấu đã xóa"
    // nên các repository đang dùng Remove() KHÔNG cần sửa
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        foreach (var entry in ChangeTracker.Entries<ISoftDeletable>()
                                           .Where(e => e.State == EntityState.Deleted))
        {
            entry.State = EntityState.Modified;          // không xóa thật nữa
            entry.Entity.IsDeleted = true;
            entry.Entity.DeletedAt = DateTime.UtcNow;
        }
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }
}