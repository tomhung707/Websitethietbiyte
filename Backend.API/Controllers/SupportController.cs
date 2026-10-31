using Backend.API.Data;
using Backend.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Backend.API.Controllers;

// Phiếu hỗ trợ khách hàng (ticket). Khách: tạo / xem / nhắn tin / đóng phiếu của chính mình.
// Nhân viên CSKH + Admin: xem tất cả, nhận xử lý, trả lời, đổi trạng thái / mức ưu tiên.
[ApiController]
[Route("api/support")]
[Authorize]
public class SupportController : ControllerBase
{
    private const int DoDaiChuDe = 200;
    private const int DoDaiNoiDung = 4000;

    private readonly AppDbContext _db;
    private readonly Services.EmailService _email;
    public SupportController(AppDbContext db, Services.EmailService email)
    {
        _db = db;
        _email = email;
    }

    // Báo cho khách qua email khi nhân viên trả lời / giải quyết / đóng phiếu.
    // EmailService tự bỏ qua nếu chưa cấu hình EmailSettings nên không ảnh hưởng luồng chính.
    private async Task GuiEmailChoKhachAsync(SupportTicket t, string tieuDe, string noiDungHtml)
    {
        var khach = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == t.UserId);
        if (khach == null || string.IsNullOrEmpty(khach.Email)) return;
        Func<string?, string?> e = System.Net.WebUtility.HtmlEncode;
        var body = $"<h3>Xin chào {e(khach.HoTen)},</h3>" +
                   $"<p>Yêu cầu hỗ trợ <strong>#{t.TicketId} – {e(t.ChuDe)}</strong> của bạn có cập nhật mới:</p>" +
                   noiDungHtml +
                   "<p>Vui lòng đăng nhập MedEquip, vào <strong>Tài khoản → Hỗ trợ của tôi</strong> để xem chi tiết và phản hồi.</p>" +
                   "<p>Trân trọng,<br/>Đội ngũ Chăm sóc khách hàng MedEquip.</p>";
        await _email.SendEmailAsync(khach.Email, $"[MedEquip] {tieuDe} – Yêu cầu hỗ trợ #{t.TicketId}", body);
    }

    private int CurrentUserId => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    private bool LaNhanVien => User.IsInRole("Admin") || User.IsInRole("NhanVienCSKH");

    private static object TomTat(SupportTicket t) => new
    {
        t.TicketId,
        t.ChuDe,
        t.LoaiVanDe,
        t.MucDoUuTien,
        t.TrangThai,
        t.OrderId,
        t.NgayTao,
        t.NgayCapNhat,
        KhachHang = new { t.User.UserId, t.User.HoTen, t.User.Email, t.User.SDT },
        NhanVienPhuTrach = t.NhanVienPhuTrach == null ? null : new { t.NhanVienPhuTrach.UserId, t.NhanVienPhuTrach.HoTen },
        SoTinNhan = t.Messages.Count,
        TinCuoi = t.Messages.OrderByDescending(m => m.NgayTao).Select(m => new { m.LaNhanVien, m.NgayTao, NoiDung = m.NoiDung.Length > 120 ? m.NoiDung.Substring(0, 120) + "…" : m.NoiDung }).FirstOrDefault()
    };

    // Phiếu gắn đơn hàng thuộc chi nhánh của đơn; phiếu chung (không gắn đơn) mọi nhân viên CSKH đều xử lý được.
    // Trả true khi người gọi là nhân viên đã gán chi nhánh và phiếu thuộc chi nhánh khác.
    private async Task<bool> NgoaiChiNhanhAsync(SupportTicket t)
    {
        if (!LaNhanVien || t.UserId == CurrentUserId || t.OrderId == null) return false;
        var phamVi = await Services.PhamViChiNhanh.LayAsync(_db, User);
        if (phamVi == null) return false;
        var chiNhanhDon = await _db.Orders.Where(o => o.OrderId == t.OrderId).Select(o => o.ChiNhanhId).FirstOrDefaultAsync();
        return chiNhanhDon != phamVi;
    }
    private ObjectResult KhacChiNhanh() => StatusCode(403, new { message = "Phiếu hỗ trợ thuộc đơn hàng của chi nhánh khác." });

    private IQueryable<SupportTicket> TruyVanPhieu() => _db.SupportTickets
        .Include(t => t.User)
        .Include(t => t.NhanVienPhuTrach)
        .Include(t => t.Messages);

    // ===== Phía khách hàng =====

    [HttpPost("tickets")]
    public async Task<IActionResult> TaoPhieu([FromBody] TaoPhieuDto dto)
    {
        var chuDe = dto.ChuDe?.Trim();
        var noiDung = dto.NoiDung?.Trim();
        if (string.IsNullOrEmpty(chuDe) || string.IsNullOrEmpty(noiDung))
            return BadRequest(new { message = "Vui lòng nhập chủ đề và mô tả vấn đề." });
        if (chuDe.Length > DoDaiChuDe) return BadRequest(new { message = $"Chủ đề tối đa {DoDaiChuDe} ký tự." });
        if (noiDung.Length > DoDaiNoiDung) return BadRequest(new { message = $"Nội dung tối đa {DoDaiNoiDung} ký tự." });

        var loai = TicketCategory.TatCa.Contains(dto.LoaiVanDe) ? dto.LoaiVanDe! : TicketCategory.Khac;
        if (dto.OrderId.HasValue && !await _db.Orders.AnyAsync(o => o.OrderId == dto.OrderId && o.UserId == CurrentUserId))
            return BadRequest(new { message = "Đơn hàng không hợp lệ hoặc không thuộc tài khoản của bạn." });

        var now = DateTime.Now;
        var ticket = new SupportTicket
        {
            UserId = CurrentUserId,
            OrderId = dto.OrderId,
            ChuDe = chuDe,
            LoaiVanDe = loai,
            // Vấn đề về đơn hàng / giao hàng có gắn đơn thì ưu tiên cao hơn một bậc
            MucDoUuTien = dto.OrderId.HasValue && loai is TicketCategory.DonHang or TicketCategory.GiaoHang ? TicketPriority.Cao : TicketPriority.TrungBinh,
            TrangThai = TicketStatus.Moi,
            NgayTao = now,
            NgayCapNhat = now
        };
        ticket.Messages.Add(new SupportMessage { NguoiGuiId = CurrentUserId, LaNhanVien = false, NoiDung = noiDung, NgayTao = now });
        _db.SupportTickets.Add(ticket);
        await _db.SaveChangesAsync();
        return Ok(new { ticket.TicketId, message = "Đã gửi yêu cầu hỗ trợ." });
    }

    [HttpGet("tickets")]
    public async Task<IActionResult> PhieuCuaToi()
    {
        var ds = await TruyVanPhieu().AsNoTracking()
            .Where(t => t.UserId == CurrentUserId)
            .OrderByDescending(t => t.NgayCapNhat)
            .ToListAsync();
        return Ok(ds.Select(TomTat));
    }

    [HttpGet("tickets/{id}")]
    public async Task<IActionResult> ChiTiet(int id)
    {
        var t = await TruyVanPhieu().AsNoTracking()
            .Include(x => x.Messages).ThenInclude(m => m.NguoiGui)
            .FirstOrDefaultAsync(x => x.TicketId == id);
        if (t == null) return NotFound(new { message = "Không tìm thấy phiếu hỗ trợ." });
        if (t.UserId != CurrentUserId && !LaNhanVien) return Forbid();
        if (await NgoaiChiNhanhAsync(t)) return KhacChiNhanh();

        return Ok(new
        {
            phieu = TomTat(t),
            tinNhan = t.Messages.OrderBy(m => m.NgayTao).Select(m => new
            {
                m.MessageId,
                m.LaNhanVien,
                m.NoiDung,
                m.NgayTao,
                TenNguoiGui = m.NguoiGui.HoTen
            })
        });
    }

    [HttpPost("tickets/{id}/messages")]
    public async Task<IActionResult> GuiTinNhan(int id, [FromBody] TinNhanDto dto)
    {
        var noiDung = dto.NoiDung?.Trim();
        if (string.IsNullOrEmpty(noiDung)) return BadRequest(new { message = "Nội dung tin nhắn không được để trống." });
        if (noiDung.Length > DoDaiNoiDung) return BadRequest(new { message = $"Tin nhắn tối đa {DoDaiNoiDung} ký tự." });

        var t = await _db.SupportTickets.FirstOrDefaultAsync(x => x.TicketId == id);
        if (t == null) return NotFound(new { message = "Không tìm thấy phiếu hỗ trợ." });
        var laChuPhieu = t.UserId == CurrentUserId;
        if (!laChuPhieu && !LaNhanVien) return Forbid();
        if (await NgoaiChiNhanhAsync(t)) return KhacChiNhanh();
        if (t.TrangThai == TicketStatus.DaDong)
            return BadRequest(new { message = "Phiếu đã đóng. Vui lòng tạo phiếu hỗ trợ mới." });

        var now = DateTime.Now;
        // Nếu nhân viên đồng thời là chủ phiếu (hiếm) thì coi như khách
        var laNhanVienTraLoi = LaNhanVien && !laChuPhieu;
        _db.SupportMessages.Add(new SupportMessage { TicketId = id, NguoiGuiId = CurrentUserId, LaNhanVien = laNhanVienTraLoi, NoiDung = noiDung, NgayTao = now });

        if (laNhanVienTraLoi)
        {
            t.NhanVienPhuTrachId ??= CurrentUserId;
            var trangThaiMoi = dto.TrangThaiSauKhiGui;
            t.TrangThai = trangThaiMoi is TicketStatus.DaGiaiQuyet or TicketStatus.DangXuLy ? trangThaiMoi : TicketStatus.ChoKhachPhanHoi;
        }
        else
        {
            // Khách nhắn tiếp: phiếu quay lại hàng đợi xử lý (kể cả khi đã đánh dấu giải quyết)
            t.TrangThai = t.TrangThai == TicketStatus.Moi ? TicketStatus.Moi : TicketStatus.DangXuLy;
        }
        t.NgayCapNhat = now;
        await _db.SaveChangesAsync();

        if (laNhanVienTraLoi)
        {
            var trich = System.Net.WebUtility.HtmlEncode(noiDung.Length > 500 ? noiDung[..500] + "…" : noiDung).Replace("\n", "<br/>");
            await GuiEmailChoKhachAsync(t, t.TrangThai == TicketStatus.DaGiaiQuyet ? "Đã giải quyết" : "Có phản hồi mới",
                $"<blockquote style=\"border-left:3px solid #0E5E6F;padding-left:12px;color:#333\">{trich}</blockquote>");
        }
        return Ok(new { message = "Đã gửi tin nhắn.", trangThai = t.TrangThai });
    }

    [HttpPost("tickets/{id}/close")]
    public async Task<IActionResult> DongPhieu(int id)
    {
        var t = await _db.SupportTickets.FirstOrDefaultAsync(x => x.TicketId == id);
        if (t == null) return NotFound(new { message = "Không tìm thấy phiếu hỗ trợ." });
        if (t.UserId != CurrentUserId && !LaNhanVien) return Forbid();
        if (await NgoaiChiNhanhAsync(t)) return KhacChiNhanh();
        t.TrangThai = TicketStatus.DaDong;
        t.NgayCapNhat = DateTime.Now;
        await _db.SaveChangesAsync();
        return Ok(new { message = "Đã đóng phiếu hỗ trợ." });
    }

    // ===== Phía nhân viên CSKH =====

    [HttpGet("admin/tickets")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> DanhSachNhanVien([FromQuery] string? trangThai, [FromQuery] string? uuTien,
        [FromQuery] bool cuaToi = false, [FromQuery] string? tuKhoa = null)
    {
        var q = TruyVanPhieu().AsNoTracking();
        if (await Services.PhamViChiNhanh.LayAsync(_db, User) is int phamVi)
            q = q.Where(t => t.OrderId == null || t.Order!.ChiNhanhId == phamVi);
        if (cuaToi) q = q.Where(t => t.NhanVienPhuTrachId == CurrentUserId);
        if (!string.IsNullOrWhiteSpace(uuTien)) q = q.Where(t => t.MucDoUuTien == uuTien);
        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            var k = tuKhoa.Trim().TrimStart('#');
            q = q.Where(t => t.ChuDe.Contains(k) || t.User.HoTen.Contains(k) || t.User.Email.Contains(k) || t.TicketId.ToString() == k);
        }

        // Đếm theo trạng thái trên cùng bộ lọc (trừ lọc trạng thái) để làm các tab
        var dem = await q.GroupBy(t => t.TrangThai).Select(g => new { g.Key, SoLuong = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.SoLuong);
        if (trangThai == "DangMo") q = q.Where(t => TicketStatus.DangMo.Contains(t.TrangThai));
        else if (!string.IsNullOrWhiteSpace(trangThai)) q = q.Where(t => t.TrangThai == trangThai);

        var thuTuUuTien = new Dictionary<string, int> { [TicketPriority.KhanCap] = 0, [TicketPriority.Cao] = 1, [TicketPriority.TrungBinh] = 2, [TicketPriority.Thap] = 3 };
        var ds = (await q.ToListAsync())
            .OrderBy(t => TicketStatus.DangMo.Contains(t.TrangThai) ? 0 : 1)
            .ThenBy(t => thuTuUuTien.GetValueOrDefault(t.MucDoUuTien, 9))
            .ThenByDescending(t => t.NgayCapNhat)
            .Select(TomTat)
            .ToList();

        return Ok(new
        {
            demTheoTrangThai = TicketStatus.TatCa.ToDictionary(s => s, s => dem.GetValueOrDefault(s)),
            soDangMo = TicketStatus.DangMo.Sum(s => dem.GetValueOrDefault(s)),
            danhSach = ds
        });
    }

    // Danh sách nhân viên có thể nhận phiếu (để chọn người phụ trách)
    [HttpGet("admin/staff")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> NhanVien()
    {
        var ds = await _db.Users.AsNoTracking()
            .Where(u => u.TrangThai && (u.Role.RoleName == "Admin" || u.Role.RoleName == "NhanVienCSKH"))
            .OrderBy(u => u.HoTen)
            .Select(u => new { u.UserId, u.HoTen, u.Role.RoleName, u.ChiNhanhId })
            .ToListAsync();
        return Ok(ds);
    }

    [HttpPost("admin/tickets/{id}/nhan")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> NhanXuLy(int id)
    {
        var t = await _db.SupportTickets.FirstOrDefaultAsync(x => x.TicketId == id);
        if (t == null) return NotFound(new { message = "Không tìm thấy phiếu hỗ trợ." });
        if (t.TrangThai == TicketStatus.DaDong) return BadRequest(new { message = "Phiếu đã đóng." });
        if (await NgoaiChiNhanhAsync(t)) return KhacChiNhanh();
        t.NhanVienPhuTrachId = CurrentUserId;
        if (t.TrangThai == TicketStatus.Moi) t.TrangThai = TicketStatus.DangXuLy;
        t.NgayCapNhat = DateTime.Now;
        await _db.SaveChangesAsync();
        return Ok(new { message = "Bạn đã nhận xử lý phiếu này." });
    }

    [HttpPut("admin/tickets/{id}")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> CapNhat(int id, [FromBody] CapNhatPhieuDto dto)
    {
        var t = await _db.SupportTickets.FirstOrDefaultAsync(x => x.TicketId == id);
        if (t == null) return NotFound(new { message = "Không tìm thấy phiếu hỗ trợ." });
        if (await NgoaiChiNhanhAsync(t)) return KhacChiNhanh();

        var trangThaiCu = t.TrangThai;
        if (dto.TrangThai != null)
        {
            if (!TicketStatus.TatCa.Contains(dto.TrangThai)) return BadRequest(new { message = "Trạng thái không hợp lệ." });
            t.TrangThai = dto.TrangThai;
        }
        if (dto.MucDoUuTien != null)
        {
            if (!TicketPriority.TatCa.Contains(dto.MucDoUuTien)) return BadRequest(new { message = "Mức ưu tiên không hợp lệ." });
            t.MucDoUuTien = dto.MucDoUuTien;
        }
        if (dto.NhanVienPhuTrachId.HasValue)
        {
            // Người phụ trách phải làm việc toàn hệ thống hoặc cùng chi nhánh với đơn của phiếu
            int? chiNhanhPhieu = t.OrderId == null ? null
                : await _db.Orders.Where(o => o.OrderId == t.OrderId).Select(o => o.ChiNhanhId).FirstOrDefaultAsync();
            var hopLe = await _db.Users.AnyAsync(u => u.UserId == dto.NhanVienPhuTrachId && u.TrangThai
                && (u.Role.RoleName == "Admin" || u.Role.RoleName == "NhanVienCSKH")
                && (u.ChiNhanhId == null || chiNhanhPhieu == null || u.ChiNhanhId == chiNhanhPhieu));
            if (!hopLe) return BadRequest(new { message = "Nhân viên phụ trách không hợp lệ hoặc thuộc chi nhánh khác." });
            t.NhanVienPhuTrachId = dto.NhanVienPhuTrachId;
        }
        t.NgayCapNhat = DateTime.Now;
        await _db.SaveChangesAsync();

        if (t.TrangThai != trangThaiCu && t.TrangThai is TicketStatus.DaGiaiQuyet or TicketStatus.DaDong)
        {
            await GuiEmailChoKhachAsync(t, t.TrangThai == TicketStatus.DaGiaiQuyet ? "Đã giải quyết" : "Đã đóng",
                t.TrangThai == TicketStatus.DaGiaiQuyet
                    ? "<p>Yêu cầu của bạn đã được đánh dấu <strong>đã giải quyết</strong>. Nếu vẫn còn vấn đề, bạn chỉ cần nhắn thêm vào yêu cầu này.</p>"
                    : "<p>Yêu cầu của bạn đã được <strong>đóng</strong>. Nếu cần hỗ trợ thêm, vui lòng gửi yêu cầu mới.</p>");
        }
        return Ok(new { message = "Đã cập nhật phiếu hỗ trợ." });
    }
}

public class TaoPhieuDto
{
    public string? ChuDe { get; set; }
    public string? LoaiVanDe { get; set; }
    public int? OrderId { get; set; }
    public string? NoiDung { get; set; }
}

public class TinNhanDto
{
    public string? NoiDung { get; set; }
    // Chỉ áp dụng khi nhân viên gửi: ChoKhachPhanHoi (mặc định) | DangXuLy | DaGiaiQuyet
    public string? TrangThaiSauKhiGui { get; set; }
}

public class CapNhatPhieuDto
{
    public string? TrangThai { get; set; }
    public string? MucDoUuTien { get; set; }
    public int? NhanVienPhuTrachId { get; set; }
}
