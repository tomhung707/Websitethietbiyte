using Backend.API.Models;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Data;
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Inventory> Inventories => Set<Inventory>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderDetail> OrderDetails => Set<OrderDetail>();
    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<ProductPromotion> ProductPromotions => Set<ProductPromotion>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<UserBehavior> UserBehaviors => Set<UserBehavior>();
    public DbSet<RecommendationLog> RecommendationLogs => Set<RecommendationLog>();
    public DbSet<Tinh> Tinhs => Set<Tinh>();
    public DbSet<PhuongXa> PhuongXas => Set<PhuongXa>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<UserAddress> UserAddresses => Set<UserAddress>();
    public DbSet<WarrantyRequest> WarrantyRequests => Set<WarrantyRequest>();
    public DbSet<WarrantyMedia> WarrantyMedias => Set<WarrantyMedia>();
    public DbSet<CustomerNote> CustomerNotes => Set<CustomerNote>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();
    public DbSet<CareActivity> CareActivities => Set<CareActivity>();
    public DbSet<ChiNhanh> ChiNhanhs => Set<ChiNhanh>();
    public DbSet<LichSuNhapKho> LichSuNhapKhos => Set<LichSuNhapKho>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WarrantyRequest>()
            .HasOne(w => w.User).WithMany().HasForeignKey(w => w.UserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WarrantyRequest>()
            .HasOne(w => w.OrderDetail).WithMany().HasForeignKey(w => w.OrderDetailId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WarrantyMedia>()
            .HasOne(wm => wm.WarrantyRequest).WithMany(w => w.WarrantyMedias).HasForeignKey(wm => wm.RequestId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Tinh>().ToTable("Tinh");
        modelBuilder.Entity<PhuongXa>().ToTable("PhuongXa");
        modelBuilder.Entity<PhuongXa>()
            .HasOne(p => p.Tinh).WithMany(t => t.PhuongXas)
            .HasForeignKey(p => p.TinhId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<User>()
            .HasOne(u => u.Tinh).WithMany().HasForeignKey(u => u.TinhId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<User>()
            .HasOne(u => u.PhuongXa).WithMany().HasForeignKey(u => u.PhuongXaId).OnDelete(DeleteBehavior.Restrict);
            
        modelBuilder.Entity<UserAddress>()
            .HasOne(ua => ua.User).WithMany(u => u.UserAddresses).HasForeignKey(ua => ua.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<UserAddress>()
            .HasOne(ua => ua.Tinh).WithMany().HasForeignKey(ua => ua.TinhId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<UserAddress>()
            .HasOne(ua => ua.PhuongXa).WithMany().HasForeignKey(ua => ua.PhuongXaId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Order>()
            .HasOne(o => o.Tinh).WithMany().HasForeignKey(o => o.TinhId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Order>()
            .HasOne(o => o.PhuongXa).WithMany().HasForeignKey(o => o.PhuongXaId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Category>()
            .HasOne(c => c.DanhMucCha)
            .WithMany(c => c.DanhMucCon)
            .HasForeignKey(c => c.DanhMucChaId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Product>()
            .Property(p => p.Gia).HasColumnType("decimal(18,0)");
        modelBuilder.Entity<Order>()
            .Property(o => o.TongTien).HasColumnType("decimal(18,0)");
        modelBuilder.Entity<Order>()
            .Property(o => o.SoTienGiam).HasColumnType("decimal(18,0)");
        modelBuilder.Entity<Order>()
            .HasOne(o => o.Promotion).WithMany().HasForeignKey(o => o.PromotionId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<OrderDetail>()
            .Property(o => o.DonGia).HasColumnType("decimal(18,0)");
        modelBuilder.Entity<Order>()
            .HasOne(o => o.NhanVienXuLy)
            .WithMany()
            .HasForeignKey(o => o.NhanVienXuLyId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Order>()
            .HasOne(o => o.User)
            .WithMany()
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ProductPromotion>()
            .HasKey(pp => new { pp.ProductId, pp.PromotionId });
        modelBuilder.Entity<ProductImage>().HasKey(pi => pi.ImageId);
        modelBuilder.Entity<UserBehavior>().HasKey(ub => ub.BehaviorId);
        modelBuilder.Entity<Product>()
            .HasMany(p => p.Inventories)
            .WithOne(i => i.Product)
            .HasForeignKey(i => i.ProductId);
        modelBuilder.Entity<Inventory>()
            .HasIndex(i => new { i.ProductId, i.ChiNhanhId }).IsUnique();
        modelBuilder.Entity<Inventory>()
            .HasOne(i => i.ChiNhanh).WithMany().HasForeignKey(i => i.ChiNhanhId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ChiNhanh>().ToTable("ChiNhanh");
        modelBuilder.Entity<LichSuNhapKho>().ToTable("LichSuNhapKho");
        modelBuilder.Entity<LichSuNhapKho>()
            .HasOne(l => l.ChiNhanh).WithMany().HasForeignKey(l => l.ChiNhanhId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<LichSuNhapKho>()
            .HasOne(l => l.NguoiNhap).WithMany().HasForeignKey(l => l.NguoiNhapId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Order>()
            .HasOne(o => o.ChiNhanh).WithMany().HasForeignKey(o => o.ChiNhanhId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<User>()
            .HasOne(u => u.ChiNhanh).WithMany().HasForeignKey(u => u.ChiNhanhId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WarrantyMedia>().HasKey(wm => wm.MediaId);
        modelBuilder.Entity<WarrantyRequest>().HasKey(w => w.RequestId);
        modelBuilder.Entity<CustomerNote>().HasKey(n => n.NoteId);
        modelBuilder.Entity<CustomerNote>()
            .HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<CustomerNote>()
            .HasOne(n => n.NhanVien).WithMany().HasForeignKey(n => n.NhanVienId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<SupportTicket>().HasKey(t => t.TicketId);
        modelBuilder.Entity<SupportTicket>()
            .HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<SupportTicket>()
            .HasOne(t => t.Order).WithMany().HasForeignKey(t => t.OrderId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<SupportTicket>()
            .HasOne(t => t.NhanVienPhuTrach).WithMany().HasForeignKey(t => t.NhanVienPhuTrachId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<SupportMessage>().HasKey(m => m.MessageId);
        modelBuilder.Entity<SupportMessage>()
            .HasOne(m => m.Ticket).WithMany(t => t.Messages).HasForeignKey(m => m.TicketId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<SupportMessage>()
            .HasOne(m => m.NguoiGui).WithMany().HasForeignKey(m => m.NguoiGuiId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Notification>().HasKey(n => n.NotificationId);
        modelBuilder.Entity<Notification>()
            .HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Notification>().Property(n => n.TieuDe).HasMaxLength(200);
        modelBuilder.Entity<Notification>().Property(n => n.NoiDung).HasMaxLength(1000);

        modelBuilder.Entity<CareActivity>().HasKey(c => c.CareId);
        modelBuilder.Entity<CareActivity>()
            .HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CareActivity>()
            .HasOne(c => c.NhanVien).WithMany().HasForeignKey(c => c.NhanVienId).OnDelete(DeleteBehavior.Restrict);
    }
}