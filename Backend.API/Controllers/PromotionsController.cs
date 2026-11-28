using Backend.API.Data;
using Backend.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Controllers;
[ApiController]
[Route("api/[controller]")]
public class PromotionsController : ControllerBase
{
    private readonly AppDbContext _db;
    public PromotionsController(AppDbContext db) => _db = db;
    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await _db.Promotions
        .Include(p => p.ProductPromotions).ThenInclude(pp => pp.Product)
        .ToListAsync());
    // Ngày kết thúc tính trọn ngày (khuyến mãi đến 31/10 thì cả ngày 31/10 vẫn dùng được)
    public static bool ConHieuLuc(Promotion p, DateTime now) =>
        p.TrangThai && p.NgayBatDau <= now && p.NgayKetThuc.Date >= now.Date;

    private static string? KiemTra(Promotion p)
    {
        if (string.IsNullOrWhiteSpace(p.TenKM)) return "Vui lòng nhập tên khuyến mãi.";
        if (p.TenKM.Length > 200) return "Tên khuyến mãi tối đa 200 ký tự.";
        if (p.PhanTramGiam < 1 || p.PhanTramGiam > 100) return "Phần trăm giảm phải từ 1 đến 100.";
        if (p.NgayKetThuc.Date < p.NgayBatDau.Date) return "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.";
        return null;
    }

    // Mã khách dùng được lúc thanh toán; sanPham rỗng = áp dụng cho mọi sản phẩm
    [HttpGet("hieu-luc")]
    public async Task<IActionResult> HieuLuc()
    {
        var now = DateTime.Now;
        var ds = await _db.Promotions.AsNoTracking().Include(p => p.ProductPromotions).Where(p => p.TrangThai).ToListAsync();
        return Ok(ds.Where(p => ConHieuLuc(p, now)).Select(p => new
        {
            p.PromotionId, p.TenKM, p.MoTa, p.PhanTramGiam, p.NgayKetThuc,
            SanPham = p.ProductPromotions.Select(x => x.ProductId)
        }));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var p = await _db.Promotions.FindAsync(id);
        return p == null ? NotFound() : Ok(p);
    }
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(Promotion dto)
    {
        if (KiemTra(dto) is string loi) return BadRequest(new { message = loi });
        dto.TenKM = dto.TenKM.Trim();
        _db.Promotions.Add(dto);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = dto.PromotionId }, dto);
    }
    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, Promotion dto)
    {
        var p = await _db.Promotions.FindAsync(id);
        if (p == null) return NotFound();
        if (KiemTra(dto) is string loi) return BadRequest(new { message = loi });
        p.TenKM = dto.TenKM.Trim();
        p.MoTa = dto.MoTa;
        p.PhanTramGiam = dto.PhanTramGiam;
        p.NgayBatDau = dto.NgayBatDau;
        p.NgayKetThuc = dto.NgayKetThuc;
        p.TrangThai = dto.TrangThai;
        await _db.SaveChangesAsync();
        return Ok(p);
    }
    [HttpPost("{id}/gan-san-pham/{productId}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GanSanPham(int id, int productId)
    {
        if (!await _db.Promotions.AnyAsync(p => p.PromotionId == id)) return NotFound(new { message = "Khuyến mãi không tồn tại" });
        if (!await _db.Products.AnyAsync(p => p.ProductId == productId)) return NotFound(new { message = "Sản phẩm không tồn tại" });
        if (await _db.ProductPromotions.AnyAsync(x => x.PromotionId == id && x.ProductId == productId))
            return BadRequest(new { message = "Sản phẩm đã được gắn khuyến mãi này" });
        _db.ProductPromotions.Add(new ProductPromotion { PromotionId = id, ProductId = productId });
        await _db.SaveChangesAsync();
        return Ok();
    }
    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await _db.Promotions.FindAsync(id);
        if (p == null) return NotFound();
        _db.ProductPromotions.RemoveRange(_db.ProductPromotions.Where(x => x.PromotionId == id));
        _db.Promotions.Remove(p);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}