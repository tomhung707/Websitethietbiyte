using Backend.API.Data;
using Backend.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Controllers;
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin,NhanVienCSKH")]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;
    public UsersController(AppDbContext db) => _db = db;
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var users = await _db.Users
            .Include(u => u.Role)
            .Select(u => new
            {
                u.UserId,
                u.HoTen,
                u.Email,
                u.SDT,
                u.TrangThai,
                u.NgayTao,
                RoleName = u.Role.RoleName,
                u.ChiNhanhId,
                TenChiNhanh = u.ChiNhanh != null ? u.ChiNhanh.TenChiNhanh : null
            })
            .OrderByDescending(u => u.UserId)
            .ToListAsync();
        return Ok(users);
    }
    
    [HttpGet("{id}/details")]
    public async Task<IActionResult> GetDetails(int id)
    {
        var currentUserRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == id);
        if (user == null) return NotFound();
        
        // Hierarchy check for viewing details (NhanVien can't view Admin)
        if (currentUserRole != "Admin" && user.Role.RoleName == "Admin")
        {
            return StatusCode(403, new { message = "Bạn không có quyền xem thông tin tài khoản Admin." });
        }
        
        var orderEntities = await _db.Orders
            .Include(o => o.OrderDetails)
            .ThenInclude(od => od.Product)
            .Where(o => o.UserId == id)
            .OrderByDescending(o => o.NgayDat)
            .ToListAsync();

        var detailIds = orderEntities.SelectMany(o => o.OrderDetails).Select(od => od.OrderDetailId).ToList();
        var warrantyRequests = await _db.WarrantyRequests
            .Where(r => detailIds.Contains(r.OrderDetailId))
            .Select(r => new { r.RequestId, r.OrderDetailId, r.LoaiYeuCau, r.TrangThai, r.NgayTao })
            .ToListAsync();

        var now = DateTime.Now;
        var orders = orderEntities.Select(o =>
        {
            var ngayNhan = WarrantyPolicy.NgayNhanHang(o);
            return new
            {
                o.OrderId,
                o.NgayDat,
                NgayGiao = ngayNhan,
                o.TongTien,
                o.TrangThai,
                Items = o.OrderDetails.Select(od => new
                {
                    od.OrderDetailId,
                    od.ProductId,
                    od.Product.TenSP,
                    od.SoLuong,
                    od.DonGia,
                    od.Product.BaoHanhThang,
                    // Chỉ đơn đã giao mới tính thời hạn đổi trả / bảo hành
                    ThoiHan = ngayNhan.HasValue ? WarrantyPolicy.TinhThoiHan(ngayNhan.Value, od.Product.BaoHanhThang, now) : null,
                    YeuCau = warrantyRequests.Where(r => r.OrderDetailId == od.OrderDetailId).OrderByDescending(r => r.NgayTao)
                })
            };
        }).ToList();

        // ===== Hồ sơ 360°: số liệu tổng hợp về khách =====
        var daGiao = orderEntities.Where(o => o.TrangThai == OrderStatus.DaGiao).ToList();
        var khongHuy = orderEntities.Where(o => o.TrangThai != OrderStatus.DaHuy).ToList();
        var lanMuaGanNhat = orderEntities.FirstOrDefault()?.NgayDat;
        var tongHop = new
        {
            TongChiTieu = daGiao.Sum(o => o.TongTien),
            SoDon = orderEntities.Count,
            SoDonDaGiao = daGiao.Count,
            SoDonHuy = orderEntities.Count(o => o.TrangThai == OrderStatus.DaHuy),
            SoDonDangXuLy = orderEntities.Count(o => o.TrangThai is OrderStatus.ChoXacNhan or OrderStatus.DaXacNhan or OrderStatus.DangGiao),
            GiaTriTB = daGiao.Count == 0 ? 0 : Math.Round(daGiao.Sum(o => o.TongTien) / daGiao.Count, 0),
            SoSanPhamDaMua = khongHuy.SelectMany(o => o.OrderDetails).Sum(d => d.SoLuong),
            LanMuaDau = orderEntities.LastOrDefault()?.NgayDat,
            LanMuaGanNhat = lanMuaGanNhat,
            SoNgayTuLanMuaCuoi = lanMuaGanNhat.HasValue ? (int?)(now.Date - lanMuaGanNhat.Value.Date).Days : null
        };

        var sanPhamHayMua = khongHuy.SelectMany(o => o.OrderDetails)
            .GroupBy(d => d.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                g.First().Product.TenSP,
                g.First().Product.HinhAnh,
                SoLuong = g.Sum(x => x.SoLuong),
                SoLanMua = g.Select(x => x.OrderId).Distinct().Count(),
                TongTien = g.Sum(x => x.SoLuong * x.DonGia)
            })
            .OrderByDescending(x => x.SoLanMua).ThenByDescending(x => x.SoLuong)
            .Take(5)
            .ToList();

        var baoHanh = await _db.WarrantyRequests
            .Where(r => r.UserId == id)
            .OrderByDescending(r => r.NgayTao)
            .Select(r => new { r.RequestId, r.OrderDetail.OrderId, r.OrderDetail.Product.TenSP, r.LoaiYeuCau, r.VanDeGapPhai, r.TrangThai, r.NgayTao })
            .ToListAsync();

        var danhGia = await _db.Reviews
            .Where(r => r.UserId == id)
            .OrderByDescending(r => r.NgayDanhGia)
            .Select(r => new { r.ReviewId, r.ProductId, r.Product.TenSP, r.SoSao, r.NoiDung, r.NgayDanhGia, DaPhanHoi = r.PhanHoi != null })
            .ToListAsync();

        var phieuHoTro = await _db.SupportTickets.AsNoTracking()
            .Where(t => t.UserId == id)
            .OrderByDescending(t => t.NgayCapNhat)
            .Select(t => new { t.TicketId, t.ChuDe, t.LoaiVanDe, t.MucDoUuTien, t.TrangThai, t.OrderId, t.NgayTao, t.NgayCapNhat, SoTinNhan = t.Messages.Count })
            .ToListAsync();

        // Nhóm khách hàng (dùng chung quy tắc với trang Khách hàng)
        object? phanNhom = null;
        if (user.Role.RoleName == "KhachHang")
        {
            var soLieu = await CustomersController.TinhSoLieuAsync(_db, new List<(int, DateTime)> { (user.UserId, user.NgayTao) });
            var (nhom, co, lyDo) = CustomerSegment.PhanLoai(soLieu[user.UserId], now);
            phanNhom = new { nhom, co, lyDo };
        }

        return Ok(new
        {
            user = new { user.UserId, user.HoTen, user.Email, user.SDT, user.Role.RoleName, user.NgayTao, user.TrangThai },
            phanNhom,
            phieuHoTro,
            tongHop,
            sanPhamHayMua,
            baoHanh,
            danhGia = new { soLuong = danhGia.Count, diemTB = danhGia.Count == 0 ? 0 : Math.Round(danhGia.Average(r => r.SoSao), 1), danhSach = danhGia },
            orders
        });
    }

    // ===== Quản trị viên thêm, sửa, xoá tài khoản =====
    // Vai trò quản trị viên được phép gán. Không tạo thêm Admin qua giao diện để tránh lạm quyền.
    private static readonly string[] VaiTroDuocGan = { "NhanVienKho", "NhanVienCSKH", "KhachHang" };

    public class TaoTaiKhoanDto
    {
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Họ tên là bắt buộc")]
        [System.ComponentModel.DataAnnotations.MaxLength(100)]
        public string HoTen { get; set; } = null!;
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Email là bắt buộc")]
        [System.ComponentModel.DataAnnotations.EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = null!;
        [System.ComponentModel.DataAnnotations.RegularExpression(@"^0\d{9}$", ErrorMessage = "Số điện thoại gồm 10 chữ số, bắt đầu bằng 0")]
        public string? SDT { get; set; }
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Mật khẩu là bắt buộc")]
        [System.ComponentModel.DataAnnotations.MinLength(6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
        public string MatKhau { get; set; } = null!;
        public string RoleName { get; set; } = "NhanVienKho";
        public int? ChiNhanhId { get; set; }
    }

    public class SuaTaiKhoanDto
    {
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Họ tên là bắt buộc")]
        [System.ComponentModel.DataAnnotations.MaxLength(100)]
        public string HoTen { get; set; } = null!;
        [System.ComponentModel.DataAnnotations.RegularExpression(@"^0\d{9}$", ErrorMessage = "Số điện thoại gồm 10 chữ số, bắt đầu bằng 0")]
        public string? SDT { get; set; }
        public string RoleName { get; set; } = null!;
        public int? ChiNhanhId { get; set; }
        // Để trống nếu không đặt lại mật khẩu
        [System.ComponentModel.DataAnnotations.MinLength(6, ErrorMessage = "Mật khẩu mới tối thiểu 6 ký tự")]
        public string? MatKhauMoi { get; set; }
        public string? RowVersion { get; set; }
    }

    private int CurrentUserId => int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);

    private async Task<string?> KiemTraVaiTroChiNhanhAsync(string roleName, int? chiNhanhId)
    {
        if (!VaiTroDuocGan.Contains(roleName)) return "Vai trò không hợp lệ.";
        if (chiNhanhId.HasValue)
        {
            if (roleName == "KhachHang") return "Chỉ tài khoản nhân viên mới gán chi nhánh.";
            if (!await _db.ChiNhanhs.AnyAsync(c => c.ChiNhanhId == chiNhanhId)) return "Chi nhánh không tồn tại.";
        }
        return null;
    }

    [HttpGet("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetById(int id)
    {
        var u = await _db.Users.AsNoTracking().Include(x => x.Role).FirstOrDefaultAsync(x => x.UserId == id);
        if (u == null) return NotFound();
        return Ok(new
        {
            u.UserId, u.HoTen, u.Email, u.SDT, u.TrangThai, u.ChiNhanhId,
            RoleName = u.Role.RoleName,
            RowVersion = u.RowVersion == null ? null : Convert.ToBase64String(u.RowVersion)
        });
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(TaoTaiKhoanDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email))
            return BadRequest(new { message = "Email đã được dùng cho tài khoản khác." });
        if (await KiemTraVaiTroChiNhanhAsync(dto.RoleName, dto.ChiNhanhId) is string loi) return BadRequest(new { message = loi });
        var role = await _db.Roles.FirstAsync(r => r.RoleName == dto.RoleName);
        var user = new User
        {
            HoTen = dto.HoTen.Trim(),
            Email = email,
            SDT = string.IsNullOrWhiteSpace(dto.SDT) ? null : dto.SDT.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.MatKhau),
            RoleId = role.RoleId,
            ChiNhanhId = dto.RoleName == "KhachHang" ? null : dto.ChiNhanhId,
            TrangThai = true
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = user.UserId }, new { user.UserId });
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, SuaTaiKhoanDto dto)
    {
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == id);
        if (user == null) return NotFound();
        if (user.Role.RoleName == "Admin")
            return StatusCode(403, new { message = "Không sửa tài khoản Admin tại đây. Admin tự đổi thông tin ở trang cá nhân." });
        if (await KiemTraVaiTroChiNhanhAsync(dto.RoleName, dto.ChiNhanhId) is string loi) return BadRequest(new { message = loi });

        user.HoTen = dto.HoTen.Trim();
        user.SDT = string.IsNullOrWhiteSpace(dto.SDT) ? null : dto.SDT.Trim();
        if (user.Role.RoleName != dto.RoleName)
            user.RoleId = (await _db.Roles.FirstAsync(r => r.RoleName == dto.RoleName)).RoleId;
        user.ChiNhanhId = dto.RoleName == "KhachHang" ? null : dto.ChiNhanhId;
        if (!string.IsNullOrEmpty(dto.MatKhauMoi))
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.MatKhauMoi);

        if (!Services.KhoaLacQuan.GanPhienBanGoc(_db.Entry(user), dto.RowVersion))
            return BadRequest(new { message = "Phiên bản dữ liệu không hợp lệ, vui lòng tải lại trang." });
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Tài khoản vừa được cập nhật bởi người khác. Vui lòng tải lại trang rồi sửa lại." });
        }
        return Ok(new { success = true });
    }

    // Chỉ xoá được tài khoản chưa phát sinh giao dịch. Tài khoản đã có đơn, đánh giá, phiếu hỗ trợ...
    // phải giữ lại để không mất lịch sử, khi đó dùng chức năng khoá tài khoản.
    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == id);
        if (user == null) return NotFound();
        if (user.Role.RoleName == "Admin" || user.UserId == CurrentUserId)
            return StatusCode(403, new { message = "Không thể xoá tài khoản Admin." });

        var coDuLieu = await _db.Orders.AnyAsync(o => o.UserId == id || o.NhanVienXuLyId == id)
            || await _db.Reviews.AnyAsync(r => r.UserId == id)
            || await _db.SupportTickets.AnyAsync(t => t.UserId == id || t.NhanVienPhuTrachId == id)
            || await _db.SupportMessages.AnyAsync(m => m.NguoiGuiId == id)
            || await _db.WarrantyRequests.AnyAsync(w => w.UserId == id)
            || await _db.CareActivities.AnyAsync(c => c.UserId == id || c.NhanVienId == id)
            || await _db.CustomerNotes.AnyAsync(n => n.NhanVienId == id)
            || await _db.LichSuNhapKhos.AnyAsync(l => l.NguoiNhapId == id);
        if (coDuLieu)
            return BadRequest(new { message = "Tài khoản đã phát sinh đơn hàng, đánh giá hoặc lịch sử xử lý nên không thể xoá. Hãy dùng chức năng Khoá tài khoản." });

        _db.UserBehaviors.RemoveRange(_db.UserBehaviors.Where(b => b.UserId == id));
        _db.RecommendationLogs.RemoveRange(_db.RecommendationLogs.Where(l => l.UserId == id));
        _db.Users.Remove(user);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { message = "Tài khoản còn dữ liệu liên quan nên không thể xoá. Hãy dùng chức năng Khoá tài khoản." });
        }
        return Ok(new { success = true });
    }

    // Gán nhân viên vào một chi nhánh (null = làm việc trên toàn hệ thống)
    public class GanChiNhanhDto { public int? ChiNhanhId { get; set; } }
    [HttpPut("{id}/chi-nhanh")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GanChiNhanh(int id, GanChiNhanhDto dto)
    {
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == id);
        if (user == null) return NotFound();
        if (user.Role.RoleName is not ("NhanVienKho" or "NhanVienCSKH"))
            return BadRequest(new { message = "Chỉ gán chi nhánh cho tài khoản nhân viên." });
        if (dto.ChiNhanhId.HasValue && !await _db.ChiNhanhs.AnyAsync(c => c.ChiNhanhId == dto.ChiNhanhId))
            return BadRequest(new { message = "Chi nhánh không tồn tại." });
        user.ChiNhanhId = dto.ChiNhanhId;
        await _db.SaveChangesAsync();
        return Ok(new { success = true });
    }

    [HttpPut("{id}/toggle-status")]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var currentUserRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == id);
        if (user == null) return NotFound();
        
        if (user.Role.RoleName == "Admin")
            return StatusCode(403, new { message = "Không thể khóa tài khoản Admin." });
            
        // Nhân viên CSKH chỉ khoá / mở khoá tài khoản khách hàng; tài khoản nhân viên do Admin quản lý
        if (currentUserRole != "Admin" && user.Role.RoleName != "KhachHang")
            return StatusCode(403, new { message = "Bạn chỉ có quyền khoá tài khoản khách hàng." });

        user.TrangThai = !user.TrangThai;
        await _db.SaveChangesAsync();
        return Ok(new { success = true });
    }
}