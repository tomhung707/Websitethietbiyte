using Backend.API.Data;
using Backend.API.Models;
using Backend.API.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Backend.API.Tests
{
    // Kiểm tra thuật toán gợi ý Top-K trên database giả lập trong bộ nhớ
    public class RecommendationTests
    {
        // 2 danh mục cha (Chẩn đoán, Vật tư), mỗi danh mục có 1 danh mục con, mỗi danh mục con 4 sản phẩm
        private static AppDbContext TaoDb()
        {
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            db.Categories.AddRange(
                new Category { CategoryId = 1, TenDanhMuc = "Chẩn đoán" },
                new Category { CategoryId = 2, TenDanhMuc = "Vật tư" },
                new Category { CategoryId = 11, TenDanhMuc = "Máy đo huyết áp", DanhMucChaId = 1 },
                new Category { CategoryId = 21, TenDanhMuc = "Khẩu trang", DanhMucChaId = 2 });
            db.Suppliers.Add(new Supplier { SupplierId = 1, TenNCC = "NCC" });
            db.ChiNhanhs.Add(new ChiNhanh { ChiNhanhId = 1, TenChiNhanh = "Chi nhánh 1", TrangThai = TrangThaiChiNhanh.HoatDong });
            for (int i = 1; i <= 8; i++)
            {
                db.Products.Add(new Product { ProductId = i, TenSP = $"SP{i}", Gia = 100_000, CategoryId = i <= 4 ? 11 : 21, SupplierId = 1, TrangThai = true });
                db.Inventories.Add(new Inventory { ProductId = i, SoLuongTon = 10 });
            }
            db.Roles.Add(new Role { RoleId = 1, RoleName = "KhachHang" });
            for (int u = 1; u <= 3; u++)
                db.Users.Add(new User { UserId = u, HoTen = $"Khach{u}", Email = $"k{u}@x.vn", PasswordHash = "x", RoleId = 1 });
            db.SaveChanges();
            return db;
        }

        private static void HanhVi(AppDbContext db, int userId, int productId, string loai, double giaTri, int soNgayTruoc = 0)
        {
            db.UserBehaviors.Add(new UserBehavior { UserId = userId, ProductId = productId, LoaiHanhVi = loai, GiaTri = giaTri, ThoiGian = DateTime.Now.AddDays(-soNgayTruoc) });
            db.SaveChanges();
        }

        [Fact]
        public async Task KhachMoi_KhongCoHanhVi_VanCoDuKGoiY()
        {
            using var db = TaoDb();
            var kq = await new RecommendationService(db).GetTopKForUserAsync(1, 5);
            Assert.Equal(5, kq.Count);
        }

        [Fact]
        public async Task GoiY_UuTienDanhMucKhachQuanTam()
        {
            using var db = TaoDb();
            HanhVi(db, 1, 5, BehaviorType.Xem, 1);   // khách 1 xem khẩu trang
            HanhVi(db, 1, 6, BehaviorType.Xem, 1);
            var kq = await new RecommendationService(db).GetTopKForUserAsync(1, 4);
            Assert.All(kq, p => Assert.InRange(p.ProductId, 5, 8));
        }

        [Fact]
        public async Task KhachKhacNhau_NhanGoiYKhacNhau()
        {
            using var db = TaoDb();
            HanhVi(db, 1, 1, BehaviorType.Xem, 1);   // khách 1 quan tâm máy đo huyết áp
            HanhVi(db, 2, 5, BehaviorType.Xem, 1);   // khách 2 quan tâm khẩu trang
            var svc = new RecommendationService(db);
            var k1 = (await svc.GetTopKForUserAsync(1, 3)).Select(p => p.ProductId).ToList();
            var k2 = (await svc.GetTopKForUserAsync(2, 3)).Select(p => p.ProductId).ToList();
            Assert.Empty(k1.Intersect(k2));
        }

        [Fact]
        public async Task SanPhamDaMua_KhongDuocGoiYLai_SanPhamDaXemVanDuocGoiY()
        {
            using var db = TaoDb();
            HanhVi(db, 1, 1, BehaviorType.Mua, 3);
            HanhVi(db, 1, 2, BehaviorType.Xem, 1);
            var kq = (await new RecommendationService(db).GetTopKForUserAsync(1, 8)).Select(p => p.ProductId).ToList();
            Assert.DoesNotContain(1, kq);
            Assert.Contains(2, kq);
        }

        [Fact]
        public async Task KhachDaTuongTacMoiSanPham_VanKhongBiRong()
        {
            using var db = TaoDb();
            for (int i = 1; i <= 8; i++) HanhVi(db, 1, i, BehaviorType.Xem, 1);
            var kq = await new RecommendationService(db).GetTopKForUserAsync(1, 6);
            Assert.Equal(6, kq.Count);
        }

        [Fact]
        public async Task KhachDaMuaHetDanhMucQuanTam_DuocBuBangSanPhamBanChay()
        {
            using var db = TaoDb();
            for (int i = 1; i <= 4; i++) HanhVi(db, 1, i, BehaviorType.Mua, 3);
            var kq = await new RecommendationService(db).GetTopKForUserAsync(1, 3);
            Assert.Equal(3, kq.Count);
            Assert.All(kq, p => Assert.InRange(p.ProductId, 5, 8));
        }

        [Fact]
        public async Task KhongGoiY_SanPhamHetHang_NgungBan_HetHanHoacDangXem()
        {
            using var db = TaoDb();
            db.Inventories.Single(i => i.ProductId == 5).SoLuongTon = 0;
            db.Products.Find(6)!.TrangThai = false;
            db.Products.Find(7)!.HanSuDung = DateTime.Today.AddDays(-1);
            db.SaveChanges();
            HanhVi(db, 1, 5, BehaviorType.Xem, 1);
            var kq = (await new RecommendationService(db).GetTopKForUserAsync(1, 8, boQuaProductId: 8)).Select(p => p.ProductId).ToList();
            Assert.DoesNotContain(5, kq);
            Assert.DoesNotContain(6, kq);
            Assert.DoesNotContain(7, kq);
            Assert.DoesNotContain(8, kq);
        }

        [Fact]
        public async Task HanhViGanDay_NangHonHanhViCu()
        {
            using var db = TaoDb();
            HanhVi(db, 1, 1, BehaviorType.Mua, 3, soNgayTruoc: 300); // mua máy đo từ lâu
            HanhVi(db, 1, 5, BehaviorType.Xem, 1, soNgayTruoc: 1);   // vừa xem khẩu trang hôm qua
            var kq = await new RecommendationService(db).GetTopKForUserAsync(1, 1);
            Assert.InRange(kq[0].ProductId, 5, 8);
        }

        [Fact]
        public async Task NhatKyGoiY_MoiSanPhamChiGhiMotLanMoiNgay()
        {
            using var db = TaoDb();
            var svc = new RecommendationService(db);
            await svc.GhiNhatKyAsync(1, new[] { 1, 2 });
            await svc.GhiNhatKyAsync(1, new[] { 1, 2, 3 });
            Assert.Equal(3, db.RecommendationLogs.Count(l => l.UserId == 1));
        }
    }
}
