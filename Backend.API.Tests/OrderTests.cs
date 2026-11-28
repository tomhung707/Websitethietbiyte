using System.Security.Claims;
using Backend.API.Controllers;
using Backend.API.Data;
using Backend.API.DTOs;
using Backend.API.Models;
using Backend.API.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Backend.API.Tests
{
    // Đặt hàng và huỷ đơn qua OrdersController: tiền do server tính, tồn kho trừ khi đặt và hoàn đúng một lần khi huỷ.
    // (Trường hợp nhiều lệnh huỷ cùng lúc cần SQL Server thật để khoá dòng nên không kiểm được bằng DB trong bộ nhớ.)
    public class OrderTests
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
            db.ChiNhanhs.Add(new ChiNhanh { ChiNhanhId = 1, TenChiNhanh = "CN1", TrangThai = TrangThaiChiNhanh.HoatDong });
            db.Inventories.Add(new Inventory { ProductId = 1, ChiNhanhId = 1, SoLuongTon = 10 });
            db.Tinhs.Add(new Tinh { TinhId = 1, TenTinh = "T" });
            db.PhuongXas.Add(new PhuongXa { PhuongXaId = 1, TenPhuongXa = "P", TinhId = 1 });
            db.Promotions.Add(new Promotion { PromotionId = 1, TenKM = "Giảm 10%", PhanTramGiam = 10, NgayBatDau = DateTime.Today.AddDays(-1), NgayKetThuc = DateTime.Today.AddDays(1) });
            db.SaveChanges();
            return db;
        }

        private static OrdersController TaoController(AppDbContext db) => new(db, NullLogger<OrdersController>.Instance,
            new ConfigurationBuilder().Build(),
            new ThongBaoService(db, new EmailService(new ConfigurationBuilder().Build()), NullLogger<ThongBaoService>.Instance))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, "1"), new Claim(ClaimTypes.Role, "KhachHang")
                    }, "test"))
                }
            }
        };

        private static OrderCreateDto DonMua(int soLuong, int? promotionId = null) => new()
        {
            SoNhaTenDuongGiao = "1 Đường A", TinhId = 1, PhuongXaId = 1, SDTNhan = "0912345678", XacNhanChinhChu = true,
            PromotionId = promotionId,
            ChiTiet = { new OrderItemDto { ProductId = 1, SoLuong = soLuong } }
        };

        private static int TonKho(AppDbContext db) => db.Inventories.AsNoTracking().Single().SoLuongTon;

        [Fact]
        public async Task DatHang_TienDoServerTinh_VaTruTonKho()
        {
            using var db = TaoDb();
            var kq = Assert.IsType<CreatedAtActionResult>(await TaoController(db).Create(DonMua(2, promotionId: 1)));
            var order = Assert.IsType<Order>(kq.Value);
            // 2 x 100.000 - 10% (20.000) + phí giao tiêu chuẩn 30.000
            Assert.Equal(20_000, order.SoTienGiam);
            Assert.Equal(210_000, order.TongTien);
            Assert.Equal(OrderStatus.ChoXacNhan, order.TrangThai);
            Assert.Equal(8, TonKho(db));
        }

        [Fact]
        public async Task DatQuaTonKho_BiTuChoi_KhongTaoDon()
        {
            using var db = TaoDb();
            Assert.IsType<BadRequestObjectResult>(await TaoController(db).Create(DonMua(11)));
            Assert.Empty(db.Orders);
            Assert.Equal(10, TonKho(db));
        }

        [Fact]
        public async Task HuyDon_HoanKhoDungMotLan()
        {
            using var db = TaoDb();
            var kq = Assert.IsType<CreatedAtActionResult>(await TaoController(db).Create(DonMua(2)));
            var orderId = ((Order)kq.Value!).OrderId;
            Assert.Equal(8, TonKho(db));

            Assert.IsType<OkObjectResult>(await TaoController(db).CancelOrder(orderId));
            Assert.Equal(10, TonKho(db));
            Assert.Equal(OrderStatus.DaHuy, db.Orders.AsNoTracking().Single().TrangThai);

            // Huỷ lần nữa bị từ chối và không cộng kho thêm
            Assert.IsType<BadRequestObjectResult>(await TaoController(db).CancelOrder(orderId));
            Assert.Equal(10, TonKho(db));
        }
    }
}
