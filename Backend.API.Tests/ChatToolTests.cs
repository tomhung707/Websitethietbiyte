using System.Text.Json;
using Backend.API.Data;
using Backend.API.Models;
using Backend.API.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Backend.API.Tests
{
    // Kiểm thử các công cụ tra cứu mà trợ lý AI dùng (không gọi Claude, chỉ kiểm tra dữ liệu trả về)
    public class ChatToolTests
    {
        private static (ChatService Chat, AppDbContext Db) TaoDuLieu()
        {
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            var cn = new ChiNhanh { ChiNhanhId = 1, TenChiNhanh = "Chi nhánh Quận 1", TrangThai = TrangThaiChiNhanh.HoatDong };
            var cnDong = new ChiNhanh { ChiNhanhId = 2, TenChiNhanh = "Chi nhánh tạm ngưng", TrangThai = TrangThaiChiNhanh.TamNgung };
            var dm = new Category { CategoryId = 1, TenDanhMuc = "Máy đo huyết áp" };
            var ncc = new Supplier { SupplierId = 1, TenNCC = "NCC" };
            db.AddRange(cn, cnDong, dm, ncc);
            db.Products.AddRange(
                new Product { ProductId = 1, TenSP = "Máy đo huyết áp bắp tay Omron", Gia = 1_000_000, BaoHanhThang = 24, CategoryId = 1, SupplierId = 1 },
                new Product { ProductId = 2, TenSP = "Máy đo huyết áp cổ tay", Gia = 600_000, CategoryId = 1, SupplierId = 1 },
                new Product { ProductId = 3, TenSP = "Máy đo huyết áp ngừng bán", Gia = 500_000, CategoryId = 1, SupplierId = 1, TrangThai = false });
            db.Inventories.AddRange(
                new Inventory { ProductId = 1, ChiNhanhId = 1, SoLuongTon = 5 },
                new Inventory { ProductId = 1, ChiNhanhId = 2, SoLuongTon = 100 });
            var km = new Promotion { PromotionId = 1, TenKM = "Ưu đãi tháng 11", PhanTramGiam = 10, NgayBatDau = DateTime.Now.AddDays(-1), NgayKetThuc = DateTime.Now.AddDays(5), TrangThai = true };
            db.Promotions.Add(km);
            db.ProductPromotions.Add(new ProductPromotion { PromotionId = 1, ProductId = 1 });
            db.SaveChanges();
            return (new ChatService(db, new ConfigurationBuilder().Build(), NullLogger<ChatService>.Instance), db);
        }

        private static IReadOnlyDictionary<string, JsonElement> Input(object o) =>
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(o))!;

        [Fact]
        public async Task TimSanPham_GoKhongDau_VanTimThay_BoQuaSanPhamNgungBan()
        {
            var (chat, _) = TaoDuLieu();
            var kq = JsonDocument.Parse(await chat.ChayCongCuAsync("tim_san_pham", Input(new { tu_khoa = "may do huyet ap" }), default)).RootElement;

            var ids = kq.GetProperty("san_pham").EnumerateArray().Select(p => p.GetProperty("product_id").GetInt32()).ToList();
            Assert.Contains(1, ids);
            Assert.Contains(2, ids);
            Assert.DoesNotContain(3, ids);
        }

        [Fact]
        public async Task TimSanPham_LocTheoGia_VaTinhGiaSauUuDai_TonKhoChiTinhChiNhanhHoatDong()
        {
            var (chat, _) = TaoDuLieu();
            var kq = JsonDocument.Parse(await chat.ChayCongCuAsync("tim_san_pham", Input(new { tu_khoa = "huyết áp", gia_toi_thieu = 800_000 }), default)).RootElement;

            var sp = Assert.Single(kq.GetProperty("san_pham").EnumerateArray());
            Assert.Equal(1, sp.GetProperty("product_id").GetInt32());
            Assert.Equal(900_000, sp.GetProperty("uu_dai").GetProperty("gia_sau_giam").GetDecimal());
            Assert.Equal(5, sp.GetProperty("ton_kho").GetInt32());
        }

        [Fact]
        public async Task ChiTiet_SanPhamNgungBan_TraVeLoi()
        {
            var (chat, _) = TaoDuLieu();
            var kq = JsonDocument.Parse(await chat.ChayCongCuAsync("chi_tiet_san_pham", Input(new { product_id = 3 }), default)).RootElement;
            Assert.True(kq.TryGetProperty("loi", out _));
        }

        [Fact]
        public async Task KhuyenMai_ChiLietKeChuongTrinhConHieuLuc()
        {
            var (chat, db) = TaoDuLieu();
            db.Promotions.Add(new Promotion { PromotionId = 2, TenKM = "Đã hết hạn", PhanTramGiam = 50, NgayBatDau = DateTime.Now.AddDays(-30), NgayKetThuc = DateTime.Now.AddDays(-10), TrangThai = true });
            db.SaveChanges();

            var kq = JsonDocument.Parse(await chat.ChayCongCuAsync("khuyen_mai_hien_tai", Input(new { }), default)).RootElement;
            var ten = Assert.Single(kq.EnumerateArray()).GetProperty("ten").GetString();
            Assert.Equal("Ưu đãi tháng 11", ten);
        }

        [Fact]
        public void ChuaCoApiKey_ThiTroLyTat()
        {
            var (chat, _) = TaoDuLieu();
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")))
                Assert.False(chat.DaCauHinh);
        }
    }
}
