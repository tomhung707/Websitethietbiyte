using System.Security.Claims;
using Backend.API.Data;
using Backend.API.DTOs;
using Backend.API.Models;
using Backend.API.Services;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Controllers;
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<OrdersController> _logger;
    private readonly IConfiguration _config;
    private readonly ThongBaoService _thongBao;
    public OrdersController(AppDbContext db, ILogger<OrdersController> logger, IConfiguration config, ThongBaoService thongBao)
    {
        _db = db;
        _logger = logger;
        _config = config;
        _thongBao = thongBao;
    }
    private int CurrentUserId => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    private string CurrentRole => User.FindFirst(ClaimTypes.Role)!.Value;
    // shortcut: trả toàn bộ đơn mỗi lần gọi (đang vài trăm đơn); khi lên vài nghìn đơn thì thêm lọc theo ngày hoặc phân trang
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var query = _db.Orders.Include(o => o.OrderDetails).ThenInclude(d => d.Product)
            .Include(o => o.User).Include(o => o.ChiNhanh).AsQueryable();
        if (CurrentRole == "KhachHang")
            query = query.Where(o => o.UserId == CurrentUserId);
        else if (await PhamViChiNhanh.LayAsync(_db, User) is int chiNhanhCuaToi)
            query = query.Where(o => o.ChiNhanhId == chiNhanhCuaToi);
        var list = await query.OrderByDescending(o => o.NgayDat).ToListAsync();
        await NapDiaChiAsync(list);
        return Ok(list);
    }
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var o = await _db.Orders.Include(x => x.OrderDetails).ThenInclude(d => d.Product)
            .Include(x => x.User).Include(x => x.ChiNhanh).Include(x => x.Promotion)
            .FirstOrDefaultAsync(x => x.OrderId == id);
        if (o == null) return NotFound();
        await NapDiaChiAsync(new[] { o });
        if (CurrentRole == "KhachHang" && o.UserId != CurrentUserId) return Forbid();
        if (!await DuocXuLyDonAsync(o)) return Forbid();
        return Ok(o);
    }
    // Nhân viên đã gán chi nhánh chỉ được xem / xử lý đơn của chi nhánh mình
    private async Task<bool> DuocXuLyDonAsync(Order o)
    {
        if (CurrentRole == "KhachHang") return true;
        var phamVi = await PhamViChiNhanh.LayAsync(_db, User);
        return phamVi == null || o.ChiNhanhId == phamVi;
    }

    // Đơn chỉ được đi tới theo thứ tự; giao không thành công (đang giao) vẫn huỷ được và hàng về kho.
    // Đơn đã giao / đã huỷ là trạng thái cuối (đổi trả sau khi giao đi qua chức năng Bảo hành & Đổi trả).
    public static readonly Dictionary<string, string[]> BuocTiepHopLe = new()
    {
        [OrderStatus.ChoXacNhan] = new[] { OrderStatus.DaXacNhan, OrderStatus.DaHuy },
        [OrderStatus.DaXacNhan] = new[] { OrderStatus.DangGiao, OrderStatus.DaHuy },
        [OrderStatus.DangGiao] = new[] { OrderStatus.DaGiao, OrderStatus.DaHuy },
    };

    // Transaction chỉ có ý nghĩa với SQL Server (DB trong bộ nhớ dùng cho unit test không hỗ trợ)
    private async Task<IDbContextTransaction?> MoTransactionAsync() =>
        _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync() : null;

    // Khoá dòng tồn kho đến hết transaction: 2 đơn đặt cùng lúc không thể cùng đọc một số tồn rồi bán vượt
    private Task<Inventory?> LayTonKhoKhoaAsync(int productId, int chiNhanhId) => _db.Database.IsSqlServer()
        ? _db.Inventories.FromSqlInterpolated($"SELECT * FROM dbo.Inventory WITH (UPDLOCK, ROWLOCK) WHERE ProductId = {productId} AND ChiNhanhId = {chiNhanhId}").FirstOrDefaultAsync()
        : _db.Inventories.FirstOrDefaultAsync(i => i.ProductId == productId && i.ChiNhanhId == chiNhanhId);

    // Khoá dòng đơn hàng đến hết transaction: 2 lệnh huỷ / đổi trạng thái cùng lúc phải xếp hàng,
    // lệnh sau đọc thấy trạng thái mới nên không hoàn kho lần thứ hai
    private Task<Order?> LayDonKhoaAsync(int id) => (_db.Database.IsSqlServer()
        ? _db.Orders.FromSqlInterpolated($"SELECT * FROM dbo.Orders WITH (UPDLOCK, ROWLOCK) WHERE OrderId = {id}")
        : _db.Orders.Where(o => o.OrderId == id)).Include(o => o.OrderDetails).FirstOrDefaultAsync();

    // Hoàn lại tồn kho về đúng chi nhánh đã xuất hàng (đơn cũ trước khi có chi nhánh = chi nhánh 1)
    private async Task HoanKhoAsync(Order order)
    {
        var chiNhanhId = order.ChiNhanhId ?? 1;
        foreach (var detail in order.OrderDetails.OrderBy(d => d.ProductId))
        {
            var inv = await LayTonKhoKhoaAsync(detail.ProductId, chiNhanhId);
            if (inv != null) inv.SoLuongTon += detail.SoLuong;
            else _db.Inventories.Add(new Inventory { ProductId = detail.ProductId, ChiNhanhId = chiNhanhId, SoLuongTon = detail.SoLuong });
        }
    }

    // Không dùng Include(Tinh/PhuongXa): đó là INNER JOIN nên đơn cũ có PhuongXaId không hợp lệ
    // (dữ liệu mẫu mặc định = 1) bị mất khỏi danh sách và mở chi tiết bị 404.
    // Nạp riêng rồi để EF tự gắn vào các đơn đang được theo dõi.
    private async Task NapDiaChiAsync(IEnumerable<Order> orders)
    {
        var tinhIds = orders.Select(o => o.TinhId).Distinct().ToList();
        var phuongXaIds = orders.Select(o => o.PhuongXaId).Distinct().ToList();
        await _db.Tinhs.Where(t => tinhIds.Contains(t.TinhId)).LoadAsync();
        await _db.PhuongXas.Where(p => phuongXaIds.Contains(p.PhuongXaId)).LoadAsync();
    }
    [HttpPost]
    public async Task<IActionResult> Create(OrderCreateDto dto)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        if (dto.ChiTiet.Count == 0) return BadRequest(new { message = "Giỏ hàng trống" });
        if (!dto.XacNhanChinhChu)
            return BadRequest(new { message = "Bạn phải xác nhận đây là thông tin chính chủ trước khi đặt hàng" });
        if (dto.PhuongThucThanhToan is not ("COD" or "Transfer"))
            return BadRequest(new { message = "Phương thức thanh toán không hợp lệ." });
        if (dto.PhuongThucGiaoHang is not ("GiaoHangTieuChuan" or "GiaoHangHoaToc"))
            return BadRequest(new { message = "Phương thức giao hàng không hợp lệ." });

        // Ràng buộc thực tế: Xã/Phường phải thuộc đúng Tỉnh/Thành phố đã chọn
        var phuongXa = await _db.PhuongXas.FirstOrDefaultAsync(p => p.PhuongXaId == dto.PhuongXaId);
        if (phuongXa == null || phuongXa.TinhId != dto.TinhId)
            return BadRequest(new { message = "Xã/Phường không thuộc Tỉnh/Thành phố đã chọn" });

        // Mỗi đơn lấy hàng từ một chi nhánh. Không chỉ định thì chọn chi nhánh đang hoạt động đủ hàng cho cả đơn.
        var chiNhanhDangBan = await _db.ChiNhanhs.Where(c => c.TrangThai == TrangThaiChiNhanh.HoatDong)
            .OrderBy(c => c.ChiNhanhId).Select(c => c.ChiNhanhId).ToListAsync();
        int chiNhanhId;
        if (dto.ChiNhanhId.HasValue)
        {
            if (!chiNhanhDangBan.Contains(dto.ChiNhanhId.Value))
                return BadRequest(new { message = "Chi nhánh đã chọn hiện không nhận đơn. Vui lòng chọn chi nhánh khác." });
            chiNhanhId = dto.ChiNhanhId.Value;
        }
        else
        {
            var canMua = dto.ChiTiet.GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.Sum(i => i.SoLuong));
            var tonKho = await _db.Inventories.AsNoTracking().Where(i => canMua.Keys.Contains(i.ProductId) && chiNhanhDangBan.Contains(i.ChiNhanhId)).ToListAsync();
            var duHang = chiNhanhDangBan.FirstOrDefault(cn => canMua.All(m => tonKho.Any(i => i.ChiNhanhId == cn && i.ProductId == m.Key && i.SoLuongTon >= m.Value)));
            chiNhanhId = duHang != 0 ? duHang : chiNhanhDangBan.FirstOrDefault();
            if (chiNhanhId == 0) return BadRequest(new { message = "Hiện chưa có chi nhánh nào nhận đơn." });
        }

        // Thông tin người mua trên hoá đơn (NĐ 123/2020, sửa đổi bởi NĐ 70/2025): doanh nghiệp và hộ kinh doanh bắt buộc MST
        // (hộ kinh doanh được dùng số định danh của chủ hộ); cá nhân chỉ ghi số định danh khi tự cung cấp.
        // Chỉ giữ đúng trường của loại người mua đã chọn, không lưu định danh thừa.
        string? maSoThueHD = null, soDinhDanhHD = null, emailHD = null;
        if (dto.XuatHoaDon)
        {
            var loai = dto.LoaiNguoiMuaHD;
            if (loai is not (HoaDonService.LoaiDoanhNghiep or HoaDonService.LoaiHoKinhDoanh or HoaDonService.LoaiCaNhan))
                return BadRequest(new { message = "Vui lòng chọn người mua là doanh nghiệp, hộ kinh doanh hay cá nhân." });
            if (string.IsNullOrWhiteSpace(dto.TenNguoiMuaHD) || string.IsNullOrWhiteSpace(dto.DiaChiHD))
                return BadRequest(new { message = loai switch
                {
                    HoaDonService.LoaiDoanhNghiep => "Vui lòng nhập tên doanh nghiệp và địa chỉ trên hoá đơn.",
                    HoaDonService.LoaiHoKinhDoanh => "Vui lòng nhập tên hộ kinh doanh và địa chỉ đăng ký.",
                    _ => "Vui lòng nhập họ tên và địa chỉ trên hoá đơn."
                } });
            if (loai == HoaDonService.LoaiCaNhan)
            {
                if (!string.IsNullOrWhiteSpace(dto.SoDinhDanhHD) && (soDinhDanhHD = HoaDonService.ChuanHoaMaSoThue(dto.SoDinhDanhHD, loai)) == null)
                    return BadRequest(new { message = "Số định danh cá nhân không hợp lệ (12 số trên căn cước), hoặc để trống nếu không cần." });
            }
            else if ((maSoThueHD = HoaDonService.ChuanHoaMaSoThue(dto.MaSoThueHD, loai)) == null)
                return BadRequest(new { message = loai == HoaDonService.LoaiDoanhNghiep
                    ? "Mã số thuế không hợp lệ (doanh nghiệp 10 số, chi nhánh 13 số dạng 0101234567-001)."
                    : "Mã số thuế hộ kinh doanh không hợp lệ (MST 10/13 số, hoặc số định danh 12 số của chủ hộ)." });
            if (!string.IsNullOrWhiteSpace(dto.EmailHD))
            {
                emailHD = dto.EmailHD.Trim();
                if (!HoaDonService.EmailHopLe(emailHD)) return BadRequest(new { message = "Email nhận hoá đơn không đúng định dạng." });
            }
        }

        // Khuyến mãi: chỉ nhận mã đang bật và còn hạn; mã có gắn sản phẩm thì chỉ giảm cho các sản phẩm đó
        Promotion? khuyenMai = null;
        if (dto.PromotionId.HasValue)
        {
            khuyenMai = await _db.Promotions.Include(p => p.ProductPromotions).FirstOrDefaultAsync(p => p.PromotionId == dto.PromotionId);
            if (khuyenMai == null || !PromotionsController.ConHieuLuc(khuyenMai, DateTime.Now))
                return BadRequest(new { message = "Mã giảm giá không tồn tại hoặc đã hết hạn." });
        }

        var order = new Order
        {
            UserId = CurrentUserId,
            SoNhaTenDuongGiao = dto.SoNhaTenDuongGiao.Trim(),
            TinhId = dto.TinhId,
            PhuongXaId = dto.PhuongXaId,
            SDTNhan = dto.SDTNhan,
            XacNhanChinhChu = dto.XacNhanChinhChu,
            GhiChu = dto.GhiChu,
            TrangThai = OrderStatus.ChoXacNhan,
            ChiNhanhId = chiNhanhId,
            XuatHoaDon = dto.XuatHoaDon,
            LoaiNguoiMuaHD = dto.XuatHoaDon ? dto.LoaiNguoiMuaHD : null,
            TenNguoiMuaHD = dto.XuatHoaDon ? dto.TenNguoiMuaHD!.Trim() : null,
            MaSoThueHD = maSoThueHD,
            SoDinhDanhHD = soDinhDanhHD,
            EmailHD = emailHD,
            DiaChiHD = dto.XuatHoaDon ? dto.DiaChiHD!.Trim() : null,
            PhuongThucThanhToan= dto.PhuongThucThanhToan,
            PhuongThucGiaoHang = dto.PhuongThucGiaoHang,
            DaThanhToan = dto.PhuongThucThanhToan != "COD"
        };
        decimal tongTien = 0, tienDuocGiam = 0;
        await using var tx = await MoTransactionAsync();
        // Gộp dòng trùng sản phẩm và khoá theo thứ tự ProductId để 2 đơn đồng thời không khoá chéo nhau
        var cacDong = dto.ChiTiet.GroupBy(i => i.ProductId).Select(g => new OrderItemDto { ProductId = g.Key, SoLuong = g.Sum(i => i.SoLuong) }).OrderBy(i => i.ProductId);
        foreach (var item in cacDong)
        {
            var product = await _db.Products.FindAsync(item.ProductId);
            if (product == null || !product.TrangThai)
                return BadRequest(new { message = "Có sản phẩm trong giỏ đã ngừng kinh doanh, vui lòng xoá khỏi giỏ hàng." });
            if (product.HanSuDung.HasValue && product.HanSuDung.Value.Date < DateTime.Now.Date)
                return BadRequest(new { message = $"Sản phẩm {product.TenSP} đã hết hạn sử dụng, không thể đặt hàng" });
            var inv = await LayTonKhoKhoaAsync(item.ProductId, chiNhanhId);
            if (inv == null || inv.SoLuongTon < item.SoLuong)
                return BadRequest(new { message = $"Sản phẩm {product.TenSP} không đủ số lượng tại chi nhánh đã chọn. (Còn lại: {inv?.SoLuongTon ?? 0})" });

            var detail = new OrderDetail
            {
                ProductId = item.ProductId,
                SoLuong = item.SoLuong,
                DonGia = product.Gia
            };
            tongTien += detail.SoLuong * detail.DonGia;
            if (khuyenMai != null && (khuyenMai.ProductPromotions.Count == 0 || khuyenMai.ProductPromotions.Any(x => x.ProductId == item.ProductId)))
                tienDuocGiam += detail.SoLuong * detail.DonGia;
            order.OrderDetails.Add(detail);
            _db.UserBehaviors.Add(new UserBehavior
            {
                UserId = CurrentUserId,
                ProductId = item.ProductId,
                LoaiHanhVi = BehaviorType.Mua,
                GiaTri = 3
            });
            inv.SoLuongTon -= item.SoLuong;
        }
        if (khuyenMai != null)
        {
            if (tienDuocGiam == 0)
                return BadRequest(new { message = $"Mã \"{khuyenMai.TenKM}\" không áp dụng cho sản phẩm nào trong giỏ hàng." });
            order.PromotionId = khuyenMai.PromotionId;
            order.SoTienGiam = Math.Round(tienDuocGiam * khuyenMai.PhanTramGiam / 100m, 0, MidpointRounding.AwayFromZero);
        }
        order.TongTien = tongTien - order.SoTienGiam + PhiGiaoHang(order.PhuongThucGiaoHang);

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        if (tx != null) await tx.CommitAsync();
        _logger.LogInformation($"[OrderCreated] Người dùng {CurrentUserId} đã tạo đơn hàng mới ID: {order.OrderId} - Tổng tiền: {order.TongTien}");
        await _thongBao.BaoTrangThaiDonAsync(order);
        return CreatedAtAction(nameof(GetById), new { id = order.OrderId }, order);
    }
    // Nội dung hoá đơn GTGT của đơn đã giao (khách xem đơn của mình, nhân viên theo phạm vi chi nhánh)
    [HttpGet("{id}/hoa-don")]
    public async Task<IActionResult> HoaDon(int id)
    {
        var o = await _db.Orders.AsNoTracking().Include(x => x.OrderDetails).ThenInclude(d => d.Product)
            .Include(x => x.Promotion).Include(x => x.User).FirstOrDefaultAsync(x => x.OrderId == id);
        if (o == null) return NotFound();
        if (CurrentRole == "KhachHang" && o.UserId != CurrentUserId) return Forbid();
        if (!await DuocXuLyDonAsync(o)) return Forbid();
        if (o.SoHoaDon == null) return BadRequest(new { message = "Đơn hàng chưa giao nên chưa lập hoá đơn." });
        await NapDiaChiAsync(new[] { o });

        var (dong, theoThue) = HoaDonService.TinhDong(o);
        var hd = _config.GetSection("HoaDon");
        return Ok(new
        {
            mauSo = hd["MauSo"] ?? "1",
            o.KyHieuHoaDon, o.SoHoaDon, o.NgayLapHoaDon, o.OrderId,
            nguoiBan = new { ten = hd["TenNguoiBan"], maSoThue = hd["MaSoThue"], diaChi = hd["DiaChi"], dienThoai = hd["DienThoai"] },
            nguoiMua = o.XuatHoaDon
                ? new { laNguoiTieuDung = false, loai = o.LoaiNguoiMuaHD, ten = o.TenNguoiMuaHD, maSoThue = o.MaSoThueHD, soDinhDanh = o.SoDinhDanhHD, diaChi = o.DiaChiHD }
                : new { laNguoiTieuDung = true, loai = (string?)null, ten = (string?)"Bán cho người tiêu dùng", maSoThue = (string?)null, soDinhDanh = (string?)null, diaChi = (string?)null },
            // Chưa kết nối hệ thống hoá đơn điện tử: đây là bản xem trước, chưa ký số, chưa có mã của cơ quan thuế
            daPhatHanh = false,
            hinhThucThanhToan = o.PhuongThucThanhToan == "Transfer" ? "Chuyển khoản" : "Tiền mặt (COD)",
            dong,
            theoThue,
            tongChuaThue = theoThue.Sum(t => t.TienChuaThue),
            tongThue = theoThue.Sum(t => t.TienThue),
            tongThanhToan = o.TongTien,
            bangChu = HoaDonService.DocSoTien(o.TongTien)
        });
    }

    public static decimal PhiGiaoHang(string phuongThuc)=> phuongThuc == "GiaoHangHoaToc" ? 50000 : 30000;

    [HttpPost("{id}/cancel")]
    public async Task<IActionResult> CancelOrder(int id)
    {
        await using var tx = await MoTransactionAsync();
        var order = await LayDonKhoaAsync(id);
        if (order == null) return NotFound();
        if (order.UserId != CurrentUserId) return Forbid();
        if (order.TrangThai != OrderStatus.ChoXacNhan) return BadRequest(new { message = "Chỉ đơn hàng chờ xác nhận mới được hủy." });
        order.TrangThai = OrderStatus.DaHuy;
        // Đơn chuyển khoản bị huỷ coi như đã hoàn tiền (mô phỏng)
        order.DaThanhToan = false;
        await HoanKhoAsync(order);
        await _db.SaveChangesAsync();
        if (tx != null) await tx.CommitAsync();
        _logger.LogWarning($"[OrderCancelled] Đơn hàng ID: {order.OrderId} đã bị hủy bởi người dùng {CurrentUserId}");
        await _thongBao.BaoTrangThaiDonAsync(order, khachTuHuy: true);
        return Ok(order);
    }
    [HttpPut("{id}/trangthai")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> CapNhatTrangThai(int id, OrderStatusUpdateDto dto)
    {
        await using var tx = await MoTransactionAsync();
        var order = await LayDonKhoaAsync(id);
        if (order == null) return NotFound();
        if (!await DuocXuLyDonAsync(order))
            return StatusCode(403, new { message = "Đơn hàng thuộc chi nhánh khác, bạn không có quyền xử lý." });

        if (order.TrangThai == dto.TrangThai) return Ok(order);
        if (!BuocTiepHopLe.TryGetValue(order.TrangThai, out var buocTiep) || !buocTiep.Contains(dto.TrangThai))
            return BadRequest(new { message = order.TrangThai switch
            {
                OrderStatus.DaHuy => "Đơn hàng đã hủy không thể chuyển sang trạng thái khác. Hãy tạo đơn mới.",
                OrderStatus.DaGiao => "Đơn hàng đã giao không thể đổi trạng thái. Đổi trả hàng hãy dùng chức năng Bảo hành & Đổi trả.",
                _ => "Không thể chuyển đơn hàng sang trạng thái này (đơn chỉ đi tới theo thứ tự xử lý)."
            } });

        if (dto.TrangThai == OrderStatus.DaHuy)
        {
            // Hoàn lại tồn kho giống như khi khách tự hủy, đơn chuyển khoản coi như đã hoàn tiền
            await HoanKhoAsync(order);
            order.DaThanhToan = false;
        }

        order.TrangThai = dto.TrangThai;
        if (dto.TrangThai == OrderStatus.DaGiao && order.NgayGiaoThanhCong == null)
        {
            order.NgayGiaoThanhCong = DateTime.Now;
        }
        // COD: giao thành công nghĩa là đã thu tiền
        if (dto.TrangThai == OrderStatus.DaGiao) order.DaThanhToan = true;
        // Lập hoá đơn khi giao hàng: số hoá đơn đánh liên tục trong năm theo ký hiệu (vd. C26TME)
        if (dto.TrangThai == OrderStatus.DaGiao && order.SoHoaDon == null)
        {
            // shortcut: 2 đơn giao đúng cùng lúc có thể lấy trùng số, khi đó unique index chặn và báo lỗi; đủ cho quy mô hiện tại
            var now = DateTime.Now;
            order.KyHieuHoaDon = $"C{now:yy}T{_config["HoaDon:KyHieuDuoi"] ?? "ME"}";
            order.SoHoaDon = (await _db.Orders.Where(o => o.KyHieuHoaDon == order.KyHieuHoaDon).MaxAsync(o => (int?)o.SoHoaDon) ?? 0) + 1;
            order.NgayLapHoaDon = now;
        }

        if (dto.NhanVienXuLyId.HasValue) order.NhanVienXuLyId = dto.NhanVienXuLyId;
        await _db.SaveChangesAsync();
        if (tx != null) await tx.CommitAsync();
        // Báo cho khách qua chuông thông báo (web, app) và email
        await _thongBao.BaoTrangThaiDonAsync(order);
        return Ok(order);
    }
}