using Backend.API.Data;
using Backend.API.Models;
using Backend.API.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Backend.API.Tests
{
    // Thông báo trạng thái đơn hàng và khoá lạc quan (RowVersion)
    public class ThongBaoVaKhoaTests
    {
        private static AppDbContext TaoDb()
        {
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            db.Roles.Add(new Role { RoleId = 1, RoleName = "KhachHang" });
            db.Users.Add(new User { UserId = 1, HoTen = "Khach", Email = "k@x.vn", PasswordHash = "x", RoleId = 1 });
            db.Categories.Add(new Category { CategoryId = 1, TenDanhMuc = "DM" });
            db.Suppliers.Add(new Supplier { SupplierId = 1, TenNCC = "NCC" });
            db.Products.Add(new Product { ProductId = 1, TenSP = "SP", Gia = 100_000, CategoryId = 1, SupplierId = 1, RowVersion = new byte[] { 1 } });
            db.SaveChanges();
            return db;
        }

        private static ThongBaoService TaoThongBao(AppDbContext db)
            => new(db, new EmailService(new ConfigurationBuilder().Build()), NullLogger<ThongBaoService>.Instance);

        [Theory]
        [InlineData(OrderStatus.DaXacNhan, "đã được xác nhận")]
        [InlineData(OrderStatus.DangGiao, "đang được giao")]
        [InlineData(OrderStatus.DaGiao, "Giao hàng thành công")]
        [InlineData(OrderStatus.DaHuy, "đã huỷ")]
        public void NoiDungThongBao_DungTheoTrangThai(string trangThai, string chuoiMongDoi)
        {
            var (tieuDe, noiDung) = ThongBaoService.SoanNoiDung(12, trangThai);
            Assert.Contains(chuoiMongDoi, tieuDe);
            Assert.Contains("#12", noiDung);
        }

        [Fact]
        public async Task DoiTrangThaiDon_TaoThongBaoChuaDocChoDungKhach()
        {
            using var db = TaoDb();
            var order = new Order { OrderId = 7, UserId = 1, TrangThai = OrderStatus.DangGiao, SoNhaTenDuongGiao = "1 A", TongTien = 130_000 };
            await TaoThongBao(db).BaoTrangThaiDonAsync(order);
            var n = Assert.Single(db.Notifications);
            Assert.Equal(1, n.UserId);
            Assert.Equal(7, n.OrderId);
            Assert.False(n.DaDoc);
            Assert.Contains("đang được giao", n.TieuDe);
        }

        [Fact]
        public async Task KhoaLacQuan_PhienBanCu_BiChanKhongGhiDe()
        {
            using var db = TaoDb();
            var p = await db.Products.FirstAsync();
            p.TenSP = "Tên mới";
            // Form sửa được mở khi RowVersion còn là {0}, trong khi CSDL đã là {1} (người khác lưu trước)
            Assert.True(KhoaLacQuan.GanPhienBanGoc(db.Entry(p), Convert.ToBase64String(new byte[] { 0 })));
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());
        }

        [Fact]
        public async Task KhoaLacQuan_DungPhienBan_LuuThanhCong()
        {
            using var db = TaoDb();
            var p = await db.Products.FirstAsync();
            p.TenSP = "Tên mới";
            Assert.True(KhoaLacQuan.GanPhienBanGoc(db.Entry(p), Convert.ToBase64String(new byte[] { 1 })));
            await db.SaveChangesAsync();
            Assert.Equal("Tên mới", (await db.Products.AsNoTracking().FirstAsync()).TenSP);
        }

        [Fact]
        public void KhoaLacQuan_ChuoiKhongHopLe_BaoLoi()
        {
            using var db = TaoDb();
            var p = db.Products.First();
            Assert.False(KhoaLacQuan.GanPhienBanGoc(db.Entry(p), "khong-phai-base64!"));
        }
    }
}
