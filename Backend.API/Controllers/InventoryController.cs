using Backend.API.Data;
using Backend.API.Models;
using Backend.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Controllers;
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin,NhanVienKho")]
public class InventoryController : ControllerBase
{
    private readonly AppDbContext _db;
    public InventoryController(AppDbContext db) => _db = db;
    // Admin xem được mọi chi nhánh (lọc bằng ?chiNhanhId), nhân viên đã gán chi nhánh chỉ thấy chi nhánh mình
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? chiNhanhId)
    {
        var phamVi = await PhamViChiNhanh.LayAsync(_db, User);
        var loc = phamVi ?? chiNhanhId;
        var list = await _db.Inventories
            .Where(i => loc == null || i.ChiNhanhId == loc)
            .OrderBy(i => i.ChiNhanhId).ThenBy(i => i.Product.TenSP)
            .Select(i => new
            {
                i.InventoryId,
                i.ProductId,
                i.Product.MaSP,
                TenSP = i.Product.TenSP,
                i.ChiNhanhId,
                i.ChiNhanh.TenChiNhanh,
                i.SoLuongTon,
                i.SoLuongToiThieu,
                i.NgayCapNhat,
                CanhBaoSapHet = i.SoLuongTon <= i.SoLuongToiThieu
            })
            .ToListAsync();
        return Ok(list);
    }
    // SoLuongTonCu: số tồn nhân viên nhìn thấy lúc mở trang (client cũ không gửi thì chỉ so với số vừa đọc từ CSDL)
    public class CapNhatKhoDto { public int SoLuongTon { get; set; } public int SoLuongToiThieu { get; set; } public int ChiNhanhId { get; set; } = 1; public int? SoLuongTonCu { get; set; } }
    [HttpPut("{productId}")]
    public async Task<IActionResult> CapNhat(int productId, CapNhatKhoDto dto)
    {
        if (dto.SoLuongTon < 0 || dto.SoLuongToiThieu < 0) return BadRequest(new { message = "Số lượng không được là số âm." });
        var phamVi = await PhamViChiNhanh.LayAsync(_db, User);
        if (phamVi != null && phamVi != dto.ChiNhanhId)
            return StatusCode(403, new { message = "Bạn chỉ được cập nhật tồn kho của chi nhánh mình." });
        var inv = await _db.Inventories.FirstOrDefaultAsync(i => i.ProductId == productId && i.ChiNhanhId == dto.ChiNhanhId);
        if (inv == null) return NotFound();
        if (dto.SoLuongTonCu is int cu) _db.Entry(inv).Property(i => i.SoLuongTon).OriginalValue = cu;
        inv.SoLuongTon = dto.SoLuongTon;
        inv.SoLuongToiThieu = dto.SoLuongToiThieu;
        inv.NgayCapNhat = DateTime.Now;
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Tồn kho của sản phẩm này vừa thay đổi (có đơn đặt hoặc huỷ). Vui lòng tải lại trang để xem số mới rồi nhập lại." });
        }
        return Ok(new { inv.InventoryId, inv.ProductId, inv.ChiNhanhId, inv.SoLuongTon, inv.SoLuongToiThieu });
    }
}
