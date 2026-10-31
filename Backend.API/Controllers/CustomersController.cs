using Backend.API.Data;
using Backend.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Backend.API.Controllers;

// Chăm sóc khách hàng (CSKH) - chỉ nhân viên CSKH và Admin
[ApiController]
[Route("api/customers")]
[Authorize(Roles = "Admin,NhanVienCSKH")]
public class CustomersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly Services.CareService _care;
    private readonly Services.EmailService _email;
    public CustomersController(AppDbContext db, Services.CareService care, Services.EmailService email)
    {
        _db = db;
        _care = care;
        _email = email;
    }

    private int CurrentUserId => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    private string? CurrentRole => User.FindFirst(ClaimTypes.Role)?.Value;

    // Số liệu phân nhóm cho nhiều khách cùng lúc (mỗi chỉ số là 1 truy vấn GroupBy chạy trên SQL)
    internal static async Task<Dictionary<int, CustomerStats>> TinhSoLieuAsync(AppDbContext db, List<(int UserId, DateTime NgayTao)> khach)
    {
        var ids = khach.Select(k => k.UserId).ToList();
        var don = await db.Orders.Where(o => ids.Contains(o.UserId))
            .GroupBy(o => o.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                SoDon = g.Count(),
                SoDonDaGiao = g.Count(o => o.TrangThai == OrderStatus.DaGiao),
                SoDonHuy = g.Count(o => o.TrangThai == OrderStatus.DaHuy),
                TongChiTieu = g.Where(o => o.TrangThai == OrderStatus.DaGiao).Sum(o => (decimal?)o.TongTien) ?? 0,
                LanMuaGanNhat = g.Max(o => (DateTime?)o.NgayDat)
            })
            .ToDictionaryAsync(x => x.UserId);
        var danhGiaThap = await db.Reviews.Where(r => ids.Contains(r.UserId) && r.SoSao <= CustomerSegment.SoSaoThap)
            .GroupBy(r => r.UserId).Select(g => new { g.Key, SoLuong = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.SoLuong);
        var bhTuChoi = await db.WarrantyRequests.Where(r => ids.Contains(r.UserId) && r.TrangThai == WarrantyRequestStatus.TuChoi)
            .GroupBy(r => r.UserId).Select(g => new { g.Key, SoLuong = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.SoLuong);

        return khach.ToDictionary(k => k.UserId, k =>
        {
            don.TryGetValue(k.UserId, out var d);
            return new CustomerStats
            {
                NgayDangKy = k.NgayTao,
                SoDon = d?.SoDon ?? 0,
                SoDonDaGiao = d?.SoDonDaGiao ?? 0,
                SoDonHuy = d?.SoDonHuy ?? 0,
                TongChiTieu = d?.TongChiTieu ?? 0,
                LanMuaGanNhat = d?.LanMuaGanNhat,
                SoDanhGiaThap = danhGiaThap.GetValueOrDefault(k.UserId),
                SoBaoHanhBiTuChoi = bhTuChoi.GetValueOrDefault(k.UserId)
            };
        });
    }

    // Danh sách khách hàng kèm nhóm. nhom = VIP | ThanThiet | Moi | KhachThuong | SapRoiBo | CanChuY
    [HttpGet]
    public async Task<IActionResult> GetCustomers([FromQuery] string? nhom, [FromQuery] string? tuKhoa)
    {
        var khach = await _db.Users.AsNoTracking()
            .Where(u => u.Role.RoleName == "KhachHang")
            .Select(u => new { u.UserId, u.HoTen, u.Email, u.SDT, u.NgayTao, u.TrangThai })
            .ToListAsync();
        var soLieu = await TinhSoLieuAsync(_db, khach.Select(k => (k.UserId, k.NgayTao)).ToList());
        var now = DateTime.Now;

        var tatCa = khach.Select(k =>
        {
            var s = soLieu[k.UserId];
            var (nhomChinh, co, lyDo) = CustomerSegment.PhanLoai(s, now);
            return new
            {
                k.UserId, k.HoTen, k.Email, k.SDT, k.NgayTao, k.TrangThai,
                Nhom = nhomChinh, Co = co, LyDo = lyDo,
                s.TongChiTieu, s.SoDon, s.SoDonDaGiao, s.SoDonHuy, s.LanMuaGanNhat,
                SoNgayTuLanMuaCuoi = s.LanMuaGanNhat.HasValue ? (int?)(now.Date - s.LanMuaGanNhat.Value.Date).Days : null
            };
        }).ToList();

        var demNhom = CustomerSegment.ThuTuNhom.Concat(CustomerSegment.ThuTuCo)
            .ToDictionary(n => n, n => tatCa.Count(k => k.Nhom == n || k.Co.Contains(n)));

        var ketQua = tatCa.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(nhom)) ketQua = ketQua.Where(k => k.Nhom == nhom || k.Co.Contains(nhom));
        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            var t = tuKhoa.Trim();
            ketQua = ketQua.Where(k => k.HoTen.Contains(t, StringComparison.OrdinalIgnoreCase)
                || k.Email.Contains(t, StringComparison.OrdinalIgnoreCase) || (k.SDT ?? "").Contains(t));
        }

        return Ok(new
        {
            tongSo = tatCa.Count,
            demNhom,
            danhSach = ketQua.OrderByDescending(k => k.TongChiTieu).ThenByDescending(k => k.LanMuaGanNhat).ToList()
        });
    }

    // ===== Cần chăm sóc sau mua =====

    [HttpGet("care")]
    public async Task<IActionResult> CanChamSoc([FromQuery] string? loai)
    {
        var tatCa = await _care.LayDanhSachAsync(await Services.PhamViChiNhanh.LayAsync(_db, User));
        var ds = string.IsNullOrEmpty(loai) ? tatCa : tatCa.Where(t => t.Loai == loai).ToList();
        var homNay = DateTime.Today;
        return Ok(new
        {
            demTheoLoai = CareTaskType.TatCa.ToDictionary(l => l, l => tatCa.Count(t => t.Loai == l)),
            tongSo = tatCa.Count,
            daXuLyHomNay = await _db.CareActivities.CountAsync(c => c.NgayThucHien >= homNay),
            danhSach = ds.OrderBy(t => t.Loai == CareTaskType.SapHetBaoHanh ? t.SoNgay : 0).ThenByDescending(t => t.Loai == CareTaskType.SapHetBaoHanh ? 0 : t.SoNgay)
        });
    }

    [HttpPost("care")]
    public async Task<IActionResult> GhiNhanChamSoc([FromBody] ChamSocDto dto)
    {
        if (!CareTaskType.TatCa.Contains(dto.Loai)) return BadRequest(new { message = "Loại việc không hợp lệ." });
        if (!CareResult.TatCa.Contains(dto.KetQua)) return BadRequest(new { message = "Kết quả không hợp lệ." });
        var task = (await _care.LayDanhSachAsync(await Services.PhamViChiNhanh.LayAsync(_db, User))).FirstOrDefault(t => t.Loai == dto.Loai && t.ThamChieuId == dto.ThamChieuId);
        if (task == null) return NotFound(new { message = "Việc này không còn trong danh sách (có thể đã được xử lý)." });

        if (dto.KetQua == CareResult.DaGuiEmail)
        {
            var (tieuDe, noiDung) = Services.CareService.MauEmail(task);
            var daGui = await _email.SendEmailAsync(task.Email, "[MedEquip] " + tieuDe, noiDung);
            if (!daGui) return BadRequest(new { message = "Không gửi được email (chưa cấu hình EmailSettings hoặc lỗi SMTP). Hãy liên hệ khách bằng cách khác rồi chọn 'Đã liên hệ'." });
        }

        var ghiChu = dto.GhiChu?.Trim();
        _db.CareActivities.Add(new CareActivity
        {
            UserId = task.UserId, LoaiViec = task.Loai, ThamChieuId = task.ThamChieuId, KetQua = dto.KetQua,
            GhiChu = string.IsNullOrEmpty(ghiChu) ? null : ghiChu[..Math.Min(ghiChu.Length, 1000)],
            NhanVienId = CurrentUserId, NgayThucHien = DateTime.Now
        });
        // Có ghi chú thì lưu luôn vào ghi chú nội bộ để xem trong hồ sơ 360°
        if (!string.IsNullOrEmpty(ghiChu) && dto.KetQua != CareResult.BoQua)
            _db.CustomerNotes.Add(new CustomerNote { UserId = task.UserId, NhanVienId = CurrentUserId, NoiDung = $"[Chăm sóc] {task.TieuDe}: {ghiChu}", NgayTao = DateTime.Now });
        await _db.SaveChangesAsync();
        return Ok(new { message = dto.KetQua == CareResult.DaGuiEmail ? "Đã gửi email nhắc cho khách." : "Đã ghi nhận." });
    }

    [HttpGet("{userId}/notes")]
    public async Task<IActionResult> GetNotes(int userId)
    {
        var notes = await _db.CustomerNotes
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.NgayTao)
            .Select(n => new
            {
                n.NoteId,
                n.NoiDung,
                n.NgayTao,
                n.NhanVienId,
                TenNhanVien = n.NhanVien.HoTen,
                CoTheXoa = n.NhanVienId == CurrentUserId || CurrentRole == "Admin"
            })
            .ToListAsync();
        return Ok(notes);
    }

    [HttpPost("{userId}/notes")]
    public async Task<IActionResult> AddNote(int userId, [FromBody] CustomerNoteDto dto)
    {
        var noiDung = dto.NoiDung?.Trim();
        if (string.IsNullOrEmpty(noiDung)) return BadRequest(new { message = "Nội dung ghi chú không được để trống." });
        if (noiDung.Length > 2000) return BadRequest(new { message = "Ghi chú tối đa 2000 ký tự." });
        if (!await _db.Users.AnyAsync(u => u.UserId == userId)) return NotFound(new { message = "Không tìm thấy khách hàng." });

        var note = new CustomerNote { UserId = userId, NhanVienId = CurrentUserId, NoiDung = noiDung, NgayTao = DateTime.Now };
        _db.CustomerNotes.Add(note);
        await _db.SaveChangesAsync();
        return Ok(new { note.NoteId });
    }

    [HttpDelete("{userId}/notes/{noteId}")]
    public async Task<IActionResult> DeleteNote(int userId, int noteId)
    {
        var note = await _db.CustomerNotes.FirstOrDefaultAsync(n => n.NoteId == noteId && n.UserId == userId);
        if (note == null) return NotFound();
        // Chỉ người viết hoặc Admin được xoá
        if (note.NhanVienId != CurrentUserId && CurrentRole != "Admin")
            return StatusCode(403, new { message = "Bạn chỉ có thể xoá ghi chú do mình viết." });
        _db.CustomerNotes.Remove(note);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

public class ChamSocDto
{
    public string Loai { get; set; } = null!;
    public int ThamChieuId { get; set; }
    public string KetQua { get; set; } = CareResult.DaLienHe;
    public string? GhiChu { get; set; }
}

public class CustomerNoteDto
{
    public string? NoiDung { get; set; }
}
