using Backend.API.Data;
using Backend.API.Models;
using Backend.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Controllers;
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin,NhanVienKho,NhanVienCSKH")]
public class DashboardController : ControllerBase
{
    private readonly AppDbContext _db;
    public DashboardController(AppDbContext db) => _db = db;
    // Khoảng thời gian của kỳ hiện tại và kỳ liền trước (cùng độ dài) để so sánh
    // Số tháng của các khoảng tính theo tháng (biểu đồ chia theo tháng, kỳ trước lùi đúng số tháng)
    private static int? SoThang(string timeRange) => timeRange switch
    {
        "6m" => 6,
        "9m" => 9,
        "year" => 12,
        _ => null
    };

    private static (DateTime Tu, DateTime Den, DateTime TuKyTruoc) TinhKy(string timeRange)
    {
        var den = DateTime.Today.AddDays(1); // hết ngày hôm nay
        var dauThangNay = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        if (SoThang(timeRange) is int n)
        {
            var tuThang = dauThangNay.AddMonths(-(n - 1));
            return (tuThang, den, tuThang.AddMonths(-n));
        }
        DateTime tu = timeRange switch
        {
            "day" => DateTime.Today,
            "month" => DateTime.Today.AddDays(-29),
            "3m" => DateTime.Today.AddDays(-90), // 13 tuần trọn + hôm nay
            _ => DateTime.Today.AddDays(-6) // week: 7 ngày gần nhất tính cả hôm nay
        };
        return (tu, den, tu - (den - tu));
    }

    private static double? PhanTramThayDoi(decimal hienTai, decimal truoc) =>
        truoc == 0 ? (hienTai == 0 ? 0 : null) : (double)Math.Round((hienTai - truoc) / truoc * 100, 1);

    [HttpGet("tong-quan")]
    public async Task<IActionResult> TongQuan([FromQuery] string timeRange = "week", [FromQuery] int? chiNhanhId = null)
    {
        var (tu, den, tuKyTruoc) = TinhKy(timeRange);
        // Nhân viên đã gán chi nhánh chỉ xem số liệu chi nhánh mình; Admin có thể chọn một chi nhánh để xem riêng
        var cn = await PhamViChiNhanh.LayAsync(_db, User) ?? chiNhanhId;
        var donHang = _db.Orders.Where(o => cn == null || o.ChiNhanhId == cn);
        var tonKhoQ = _db.Inventories.Where(i => cn == null || i.ChiNhanhId == cn);
        if (timeRange == "all")
        {
            // Toàn bộ thời gian: từ tháng có đơn đầu tiên, không có kỳ trước để so sánh
            var donDauTien = await donHang.MinAsync(o => (DateTime?)o.NgayDat) ?? DateTime.Today;
            tu = new DateTime(donDauTien.Year, donDauTien.Month, 1);
            tuKyTruoc = tu;
        }

        // Dữ liệu nhỏ (vài trăm đơn) nên tải 2 kỳ một lần rồi tính trên bộ nhớ cho gọn
        var orders = await donHang.AsNoTracking()
            .Include(o => o.OrderDetails).ThenInclude(d => d.Product)
            .Where(o => o.NgayDat >= tuKyTruoc && o.NgayDat < den)
            .ToListAsync();
        var kyNay = orders.Where(o => o.NgayDat >= tu).ToList();
        var kyTruoc = orders.Where(o => o.NgayDat < tu).ToList();

        // Doanh thu = đơn đã giao (tiền thực thu); Doanh số / SL bán = mọi đơn không bị hủy
        decimal DoanhThu(List<Order> ds) => ds.Where(o => o.TrangThai == OrderStatus.DaGiao).Sum(o => o.TongTien);
        int SoDonGiao(List<Order> ds) => ds.Count(o => o.TrangThai == OrderStatus.DaGiao);
        int SlBan(List<Order> ds) => ds.Where(o => o.TrangThai != OrderStatus.DaHuy).SelectMany(o => o.OrderDetails).Sum(d => d.SoLuong);
        decimal TyLeHuy(List<Order> ds) => ds.Count == 0 ? 0 : Math.Round(ds.Count(o => o.TrangThai == OrderStatus.DaHuy) * 100m / ds.Count, 1);
        decimal GiaTriTB(List<Order> ds) => SoDonGiao(ds) == 0 ? 0 : Math.Round(DoanhThu(ds) / SoDonGiao(ds), 0);

        var khachRole = await _db.Roles.Where(r => r.RoleName == "KhachHang").Select(r => r.RoleId).FirstOrDefaultAsync();
        var khachMoiKyNay = await _db.Users.CountAsync(u => u.RoleId == khachRole && u.NgayTao >= tu && u.NgayTao < den);
        var khachMoiKyTruoc = await _db.Users.CountAsync(u => u.RoleId == khachRole && u.NgayTao >= tuKyTruoc && u.NgayTao < tu);

        object Kpi(decimal hienTai, decimal truoc) => new { giaTri = hienTai, kyTruoc = truoc, thayDoi = PhanTramThayDoi(hienTai, truoc) };
        var kpi = new
        {
            doanhThu = Kpi(DoanhThu(kyNay), DoanhThu(kyTruoc)),
            soDon = Kpi(kyNay.Count, kyTruoc.Count),
            giaTriTrungBinh = Kpi(GiaTriTB(kyNay), GiaTriTB(kyTruoc)),
            sanPhamDaBan = Kpi(SlBan(kyNay), SlBan(kyTruoc)),
            khachHangMoi = Kpi(khachMoiKyNay, khachMoiKyTruoc),
            tyLeHuy = Kpi(TyLeHuy(kyNay), TyLeHuy(kyTruoc))
        };

        // Biểu đồ theo thời gian: giờ (hôm nay), ngày (7/30 ngày), tháng (12 tháng)
        var nhanThoiGian = new List<string>();
        var doanhThuTheoMoc = new List<decimal>();
        var soDonTheoMoc = new List<int>();
        void ThemMoc(string nhan, Func<Order, bool> thuoc)
        {
            var ds = kyNay.Where(thuoc).ToList();
            nhanThoiGian.Add(nhan);
            doanhThuTheoMoc.Add(DoanhThu(ds));
            soDonTheoMoc.Add(ds.Count);
        }
        if (timeRange == "day")
            for (int h = 0; h < 24; h++) { var gio = h; ThemMoc($"{h:00}h", o => o.NgayDat.Hour == gio); }
        else if (SoThang(timeRange) != null || timeRange == "all")
            for (var m = tu; m < den; m = m.AddMonths(1)) { var thang = m; ThemMoc(m.ToString("MM/yyyy"), o => o.NgayDat.Year == thang.Year && o.NgayDat.Month == thang.Month); }
        else if (timeRange == "3m")
            // Theo tuần (7 ngày một cột), cột cuối có thể ngắn hơn 7 ngày
            for (var w = tu; w < den; w = w.AddDays(7))
            {
                var batDau = w; var ketThuc = w.AddDays(7) < den ? w.AddDays(7) : den;
                ThemMoc($"{batDau:dd/MM}", o => o.NgayDat >= batDau && o.NgayDat < ketThuc);
            }
        else
            for (var d = tu; d < den; d = d.AddDays(1)) { var ngay = d; ThemMoc(d.ToString("dd/MM"), o => o.NgayDat.Date == ngay); }

        var chiTietKhongHuy = kyNay.Where(o => o.TrangThai != OrderStatus.DaHuy).SelectMany(o => o.OrderDetails).ToList();

        var tonKho = (await tonKhoQ.AsNoTracking().Select(i => new { i.ProductId, i.SoLuongTon }).ToListAsync())
            .GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.Sum(i => i.SoLuongTon));
        // Doanh thu từng sản phẩm: doanhSo = mọi đơn không hủy, doanhThu = chỉ đơn đã giao (khớp ô Doanh thu)
        var daGiaoIds = kyNay.Where(o => o.TrangThai == OrderStatus.DaGiao).Select(o => o.OrderId).ToHashSet();
        var tongDoanhThuKy = DoanhThu(kyNay);
        var sanPhamDaBan = chiTietKhongHuy
            .GroupBy(d => d.ProductId)
            .Select(g =>
            {
                var doanhThu = g.Where(x => daGiaoIds.Contains(x.OrderId)).Sum(x => x.SoLuong * x.DonGia);
                var soLuong = g.Sum(x => x.SoLuong);
                var doanhSo = g.Sum(x => x.SoLuong * x.DonGia);
                return new
                {
                    productId = g.Key,
                    tenSP = g.First().Product.TenSP,
                    soLuongBan = soLuong,
                    doanhSo,
                    doanhThu,
                    tyTrong = tongDoanhThuKy == 0 ? 0 : Math.Round(doanhThu * 100 / tongDoanhThuKy, 1),
                    giaBanTB = soLuong == 0 ? 0 : Math.Round(doanhSo / soLuong, 0),
                    soDon = g.Select(x => x.OrderId).Distinct().Count(),
                    tonKho = tonKho.GetValueOrDefault(g.Key)
                };
            })
            .OrderByDescending(x => x.doanhThu).ThenByDescending(x => x.doanhSo)
            .ToList();
        var topSanPham = sanPhamDaBan.OrderByDescending(x => x.soLuongBan).ThenByDescending(x => x.doanhSo).Take(10).ToList();
        var topDoanhThu = sanPhamDaBan.Take(10).ToList();

        // Gộp về danh mục cha để biểu đồ không quá nhiều cột
        var danhMuc = await _db.Categories.AsNoTracking().ToDictionaryAsync(c => c.CategoryId);
        string TenDanhMucCha(int id)
        {
            if (!danhMuc.TryGetValue(id, out var c)) return "Khác";
            return c.DanhMucChaId.HasValue && danhMuc.TryGetValue(c.DanhMucChaId.Value, out var cha) ? cha.TenDanhMuc : c.TenDanhMuc;
        }
        var doanhSoTheoDanhMuc = chiTietKhongHuy
            .GroupBy(d => TenDanhMucCha(d.Product.CategoryId))
            .Select(g => new { tenDanhMuc = g.Key, doanhSo = g.Sum(x => x.SoLuong * x.DonGia), soLuongBan = g.Sum(x => x.SoLuong) })
            .OrderByDescending(x => x.doanhSo)
            .ToList();

        var thuTuTrangThai = new[] { OrderStatus.ChoXacNhan, OrderStatus.DaXacNhan, OrderStatus.DangGiao, OrderStatus.DaGiao, OrderStatus.DaHuy };
        var donTheoTrangThai = thuTuTrangThai.Select(t => new { trangThai = t, soDon = kyNay.Count(o => o.TrangThai == t) }).ToList();

        var thanhToan = kyNay.GroupBy(o => o.PhuongThucThanhToan)
            .Select(g => new { phuongThuc = g.Key, soDon = g.Count() }).OrderByDescending(x => x.soDon).ToList();

        // Thứ 2 -> Chủ nhật
        var tenThu = new[] { "T2", "T3", "T4", "T5", "T6", "T7", "CN" };
        var donTheoThu = Enumerable.Range(0, 7).Select(i => new
        {
            thu = tenThu[i],
            soDon = kyNay.Count(o => ((int)o.NgayDat.DayOfWeek + 6) % 7 == i)
        }).ToList();

        var sapHetHang = await tonKhoQ.AsNoTracking()
            .Where(i => i.SoLuongTon <= i.SoLuongToiThieu && i.Product.TrangThai)
            .OrderBy(i => i.SoLuongTon)
            .Select(i => new { i.ProductId, i.Product.TenSP, i.SoLuongTon, i.SoLuongToiThieu, i.ChiNhanh.TenChiNhanh })
            .Take(8)
            .ToListAsync();
        var soSapHetHang = await tonKhoQ.CountAsync(i => i.SoLuongTon <= i.SoLuongToiThieu && i.Product.TrangThai);

        var daBanIds = chiTietKhongHuy.Select(d => d.ProductId).Distinct().ToList();
        var chuaBanDuoc = await _db.Products.AsNoTracking()
            .Where(p => p.TrangThai && !daBanIds.Contains(p.ProductId))
            .Select(p => new { p.ProductId, p.TenSP, tonKho = p.Inventories.Where(i => cn == null || i.ChiNhanhId == cn).Sum(i => (int?)i.SoLuongTon) ?? 0 })
            .OrderByDescending(p => p.tonKho)
            .ToListAsync();

        var danhGia = await _db.Reviews.AsNoTracking().Where(r => r.NgayDanhGia >= tu && r.NgayDanhGia < den).Select(r => r.SoSao).ToListAsync();

        var totalBehaviors = await _db.UserBehaviors.CountAsync();
        var recommendedSales = await _db.OrderDetails
            .Where(d => d.Order.TrangThai == OrderStatus.DaGiao &&
                        _db.RecommendationLogs.Any(rl => rl.UserId == d.Order.UserId && rl.ProductId == d.ProductId && rl.ThoiGian <= d.Order.NgayDat))
            .SumAsync(d => (int?)d.SoLuong) ?? 0;

        return Ok(new
        {
            ky = new { tu, den = den.AddDays(-1), tuKyTruoc, timeRange, chiNhanhId = cn },
            soChiNhanh = await _db.ChiNhanhs.CountAsync(),
            kpi,
            canXuLy = new
            {
                donChoXacNhan = await donHang.CountAsync(o => o.TrangThai == OrderStatus.ChoXacNhan),
                baoHanhChoDuyet = await _db.WarrantyRequests.CountAsync(r => r.TrangThai == WarrantyRequestStatus.ChoDuyet && (cn == null || r.OrderDetail.Order.ChiNhanhId == cn)),
                danhGiaChuaPhanHoi = await _db.Reviews.CountAsync(r => r.PhanHoi == null),
                phieuHoTroMo = await _db.SupportTickets.CountAsync(t => TicketStatus.DangMo.Contains(t.TrangThai) && (cn == null || t.OrderId == null || t.Order!.ChiNhanhId == cn)),
                phieuHoTroMoi = await _db.SupportTickets.CountAsync(t => t.TrangThai == TicketStatus.Moi && (cn == null || t.OrderId == null || t.Order!.ChiNhanhId == cn)),
                soSapHetHang
            },
            tongSanPham = await _db.Products.CountAsync(p => p.TrangThai),
            thoiGian = new { nhan = nhanThoiGian, doanhThu = doanhThuTheoMoc, soDon = soDonTheoMoc },
            topSanPham,
            topDoanhThu,
            sanPhamDaBan,
            doanhSoTheoDanhMuc,
            donTheoTrangThai,
            thanhToan,
            donTheoThu,
            sapHetHang,
            chuaBanDuoc = new { soLuong = chuaBanDuoc.Count, danhSach = chuaBanDuoc.Take(8) },
            danhGia = new { soLuong = danhGia.Count, diemTB = danhGia.Count == 0 ? 0 : Math.Round(danhGia.Average(), 1) },
            totalBehaviors,
            recommendedSales
        });
    }

    [HttpPost("seed-data")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SeedData()
    {
        if (!await _db.Categories.AnyAsync()) {
            _db.Categories.AddRange(
                new Category { TenDanhMuc = "Máy đo huyết áp", MoTa = "Các loại máy đo huyết áp" },
                new Category { TenDanhMuc = "Thiết bị trợ thính", MoTa = "Máy trợ thính cao cấp" },
                new Category { TenDanhMuc = "Vật tư y tế", MoTa = "Vật tư tiêu hao" }
            );
            await _db.SaveChangesAsync();
        }

        if (!await _db.Suppliers.AnyAsync()) {
            _db.Suppliers.AddRange(
                new Supplier { TenNCC = "Công ty TBYT Mẫu", DiaChi = "Hà Nội", SDT = "0988888888" }
            );
            await _db.SaveChangesAsync();
        }

        if (!await _db.Products.AnyAsync()) {
            var catId = _db.Categories.First().CategoryId;
            var supId = _db.Suppliers.First().SupplierId;
            var productsToSeed = new List<Product>
            {
                new Product { TenSP = "Máy đo huyết áp Omron", Gia = 850000, CategoryId = catId, SupplierId = supId, TrangThai = true, HinhAnh = "/images/products/omron.jpg" },
                new Product { TenSP = "Máy trợ thính Beurer", Gia = 1200000, CategoryId = catId, SupplierId = supId, TrangThai = true, HinhAnh = "/images/products/beurer.jpg" },
                new Product { TenSP = "Nhiệt kế hồng ngoại", Gia = 650000, CategoryId = catId, SupplierId = supId, TrangThai = true, HinhAnh = "/images/products/nhietke.jpg" },
                new Product { TenSP = "Máy xông khí dung", Gia = 950000, CategoryId = catId, SupplierId = supId, TrangThai = true, HinhAnh = "/images/products/khidung.jpg" },
                new Product { TenSP = "Que test đường huyết", Gia = 350000, CategoryId = catId, SupplierId = supId, TrangThai = true, HinhAnh = "/images/products/quetest.jpg" }
            };
            _db.Products.AddRange(productsToSeed);
            await _db.SaveChangesAsync();

            foreach(var p in productsToSeed)
                _db.Inventories.Add(new Inventory { ProductId = p.ProductId, SoLuongTon = 50, SoLuongToiThieu = 5 });
            await _db.SaveChangesAsync();
        }

        var khRole = await _db.Roles.FirstOrDefaultAsync(r => r.RoleName == "KhachHang");
        if (khRole == null) {
            khRole = new Role { RoleName = "KhachHang" };
            _db.Roles.Add(khRole);
            await _db.SaveChangesAsync();
        }

        var users = await _db.Users.Where(u => u.RoleId == khRole.RoleId).ToListAsync();
        if (!users.Any()) {
            var newUser = new User { HoTen = "Khách Hàng Demo", Email = "khachhang@demo.com", PasswordHash = BCrypt.Net.BCrypt.HashPassword("123456aA@"), RoleId = khRole.RoleId, TrangThai = true, SDT = "0900000000", DiaChi = "Hà Nội" };
            _db.Users.Add(newUser);
            await _db.SaveChangesAsync();
            users.Add(newUser);
        }

        var products = await _db.Products.ToListAsync();
        var random = new Random();
        var orders = new List<Order>();

        var diaChiDemo = await _db.PhuongXas.FirstOrDefaultAsync();
        if (diaChiDemo == null)
            return BadRequest(new { message = "Chưa có dữ liệu Tỉnh/Quận-Huyện/Phường-Xã. Hãy chạy script diachi_seed.sql trước." });

        for (int i = 0; i < 50; i++)
        {
            var user = users[random.Next(users.Count)];
            var ngayDat = DateTime.Today.AddDays(-random.Next(0, 30));
            var order = new Order
            {
                UserId = user.UserId,
                ChiNhanhId = 1,
                NgayDat = ngayDat,
                TrangThai = OrderStatus.DaGiao,
                SoNhaTenDuongGiao = "123 Đường Demo",
                TinhId = diaChiDemo.TinhId,
                PhuongXaId = diaChiDemo.PhuongXaId,
                SDTNhan = user.SDT ?? "0987654321",
                XacNhanChinhChu = true,
                PhuongThucThanhToan = "COD",
                DaThanhToan = true,
                OrderDetails = new List<OrderDetail>()
            };

            int numItems = random.Next(1, 4);
            decimal tongTien = 0;
            for (int j = 0; j < numItems; j++)
            {
                var product = products[random.Next(products.Count)];
                int soLuong = random.Next(1, 3);
                tongTien += product.Gia * soLuong;
                order.OrderDetails.Add(new OrderDetail { ProductId = product.ProductId, SoLuong = soLuong, DonGia = product.Gia });
            }

            order.TongTien = tongTien;
            orders.Add(order);
        }

        _db.Orders.AddRange(orders);
        await _db.SaveChangesAsync();

        return Ok(new { message = "Tạo dữ liệu mẫu thành công! Đã tạo 5 Sản phẩm và 50 đơn hàng giả lập." });
    }
}