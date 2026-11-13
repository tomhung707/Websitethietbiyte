using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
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
public class ChiNhanhController : ControllerBase
{
    private readonly AppDbContext _db;
    public ChiNhanhController(AppDbContext db) => _db = db;

    public class ChiNhanhDto
    {
        [Required(ErrorMessage = "Vui lòng nhập tên chi nhánh"), MaxLength(200)]
        public string TenChiNhanh { get; set; } = null!;
        [MaxLength(500)] public string? DiaChi { get; set; }
        [MaxLength(20)] public string? SDT { get; set; }
    }
    public class TrangThaiDto { public string TrangThai { get; set; } = null!; }

    // Danh sách chi nhánh khách được chọn khi đặt hàng
    [HttpGet("cong-khai")]
    [AllowAnonymous]
    public async Task<IActionResult> CongKhai() =>
        Ok(await _db.ChiNhanhs.AsNoTracking()
            .Where(c => c.TrangThai == TrangThaiChiNhanh.HoatDong)
            .OrderBy(c => c.ChiNhanhId)
            .Select(c => new { c.ChiNhanhId, c.TenChiNhanh, c.DiaChi, c.SDT })
            .ToListAsync());

    // Nhân viên đã gán chi nhánh chỉ thấy chi nhánh mình
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var phamVi = await PhamViChiNhanh.LayAsync(_db, User);
        var ds = await _db.ChiNhanhs.AsNoTracking()
            .Where(c => phamVi == null || c.ChiNhanhId == phamVi)
            .OrderBy(c => c.ChiNhanhId)
            .Select(c => new
            {
                c.ChiNhanhId, c.TenChiNhanh, c.DiaChi, c.SDT, c.TrangThai, c.NgayTao,
                SoMatHang = _db.Inventories.Count(i => i.ChiNhanhId == c.ChiNhanhId && i.SoLuongTon > 0),
                TongTon = _db.Inventories.Where(i => i.ChiNhanhId == c.ChiNhanhId).Sum(i => (int?)i.SoLuongTon) ?? 0,
                SoSapHet = _db.Inventories.Count(i => i.ChiNhanhId == c.ChiNhanhId && i.SoLuongTon <= i.SoLuongToiThieu),
                SoNhanVien = _db.Users.Count(u => u.ChiNhanhId == c.ChiNhanhId),
                DonChoXacNhan = _db.Orders.Count(o => o.ChiNhanhId == c.ChiNhanhId && o.TrangThai == OrderStatus.ChoXacNhan),
                LanNhapCuoi = _db.LichSuNhapKhos.Where(l => l.ChiNhanhId == c.ChiNhanhId).Max(l => (DateTime?)l.NgayNhap)
            })
            .ToListAsync();
        return Ok(new { phamVi, danhSach = ds });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var phamVi = await PhamViChiNhanh.LayAsync(_db, User);
        if (phamVi != null && phamVi != id) return Forbid();
        var cn = await _db.ChiNhanhs.AsNoTracking().FirstOrDefaultAsync(c => c.ChiNhanhId == id);
        return cn == null ? NotFound() : Ok(cn);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(ChiNhanhDto dto)
    {
        var ten = dto.TenChiNhanh.Trim();
        if (await _db.ChiNhanhs.AnyAsync(c => c.TenChiNhanh == ten))
            return BadRequest(new { message = $"Đã có chi nhánh tên \"{ten}\"." });
        // Chi nhánh mới chưa bán được cho đến khi nhập tồn kho bằng Excel lần đầu
        var cn = new ChiNhanh { TenChiNhanh = ten, DiaChi = dto.DiaChi?.Trim(), SDT = dto.SDT?.Trim(), TrangThai = TrangThaiChiNhanh.ChuaSanSang };
        _db.ChiNhanhs.Add(cn);
        await _db.SaveChangesAsync();
        return Ok(cn);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, ChiNhanhDto dto)
    {
        var cn = await _db.ChiNhanhs.FindAsync(id);
        if (cn == null) return NotFound();
        var ten = dto.TenChiNhanh.Trim();
        if (await _db.ChiNhanhs.AnyAsync(c => c.TenChiNhanh == ten && c.ChiNhanhId != id))
            return BadRequest(new { message = $"Đã có chi nhánh tên \"{ten}\"." });
        cn.TenChiNhanh = ten;
        cn.DiaChi = dto.DiaChi?.Trim();
        cn.SDT = dto.SDT?.Trim();
        await _db.SaveChangesAsync();
        return Ok(cn);
    }

    // Chỉ chuyển qua lại Hoạt động / Tạm ngưng; "Chưa sẵn sàng" chỉ thoát ra bằng một lần nhập Excel thành công
    [HttpPut("{id}/trang-thai")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DoiTrangThai(int id, TrangThaiDto dto)
    {
        var cn = await _db.ChiNhanhs.FindAsync(id);
        if (cn == null) return NotFound();
        if (dto.TrangThai is not (TrangThaiChiNhanh.HoatDong or TrangThaiChiNhanh.TamNgung))
            return BadRequest(new { message = "Trạng thái không hợp lệ." });
        if (cn.TrangThai == TrangThaiChiNhanh.ChuaSanSang)
            return BadRequest(new { message = "Chi nhánh chưa nhập tồn kho. Hãy nhập file Excel tồn kho trước khi mở bán." });
        if (dto.TrangThai == TrangThaiChiNhanh.TamNgung
            && !await _db.ChiNhanhs.AnyAsync(c => c.ChiNhanhId != id && c.TrangThai == TrangThaiChiNhanh.HoatDong))
            return BadRequest(new { message = "Cần ít nhất một chi nhánh đang hoạt động để khách đặt hàng." });
        cn.TrangThai = dto.TrangThai;
        await _db.SaveChangesAsync();
        return Ok(cn);
    }

    // File mẫu: liệt kê sẵn sản phẩm đang bán (kèm tồn kho hiện tại của chi nhánh nếu có)
    [HttpGet("mau-excel")]
    [Authorize(Roles = "Admin,NhanVienKho")]
    public async Task<IActionResult> MauExcel([FromServices] NhapKhoExcelService svc, [FromQuery] int? chiNhanhId)
    {
        var bytes = await svc.TaoFileMauAsync(chiNhanhId);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"MauNhapKho_ChiNhanh{chiNhanhId}.xlsx");
    }

    [HttpPost("{id}/nhap-excel")]
    [Authorize(Roles = "Admin,NhanVienKho")]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> NhapExcel(int id, [FromServices] NhapKhoExcelService svc,
        IFormFile? file, [FromForm] string cheDo = NhapKhoExcelService.DatLai, [FromForm] bool xemTruoc = true)
    {
        var phamVi = await PhamViChiNhanh.LayAsync(_db, User);
        if (phamVi != null && phamVi != id)
            return StatusCode(403, new { message = "Bạn chỉ được nhập kho cho chi nhánh của mình." });
        var cn = await _db.ChiNhanhs.AsNoTracking().FirstOrDefaultAsync(c => c.ChiNhanhId == id);
        if (cn == null) return NotFound(new { message = "Chi nhánh không tồn tại." });
        if (file == null || file.Length == 0) return BadRequest(new { message = "Vui lòng chọn file Excel." });
        if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Chỉ hỗ trợ file .xlsx. Nếu đang dùng .xls hoặc .csv, hãy mở bằng Excel và lưu lại dạng .xlsx." });
        if (file.Length > 5_000_000) return BadRequest(new { message = "File quá lớn (tối đa 5 MB)." });
        if (cheDo is not (NhapKhoExcelService.DatLai or NhapKhoExcelService.CongThem))
            return BadRequest(new { message = "Chế độ nhập không hợp lệ." });

        var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        await using var stream = file.OpenReadStream();
        try
        {
            return Ok(await svc.NhapAsync(stream, file.FileName, cn, cheDo, xemTruoc, userId));
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Tồn kho vừa thay đổi trong lúc nhập (có đơn đặt hoặc huỷ). Chưa có gì được lưu, vui lòng nhập lại file." });
        }
    }

    [HttpGet("{id}/lich-su-nhap")]
    [Authorize(Roles = "Admin,NhanVienKho")]
    public async Task<IActionResult> LichSuNhap(int id)
    {
        var phamVi = await PhamViChiNhanh.LayAsync(_db, User);
        if (phamVi != null && phamVi != id) return Forbid();
        return Ok(await _db.LichSuNhapKhos.AsNoTracking()
            .Where(l => l.ChiNhanhId == id)
            .OrderByDescending(l => l.NgayNhap)
            .Take(20)
            .Select(l => new { l.LichSuNhapKhoId, l.TenFile, l.CheDo, l.SoDongTonKho, l.SoSanPhamMoi, l.SoDanhMucMoi, l.NgayNhap, NguoiNhap = l.NguoiNhap.HoTen })
            .ToListAsync());
    }
}
