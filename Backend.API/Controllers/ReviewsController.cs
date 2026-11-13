using System.Security.Claims;
using Backend.API.Data;
using Backend.API.DTOs;
using Backend.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Controllers;
[ApiController]
[Route("api/[controller]")]
public class ReviewsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ReviewsController(AppDbContext db) => _db = db;
    // So khớp nguyên từ: "ngu" bị chặn nhưng "nguồn", "nguyên" thì không
    private static readonly System.Text.RegularExpressions.Regex TuNhayCam = new(
        @"(?<![\p{L}\p{N}])(ngu|dm|đm|vl|cho đe|chó đẻ|dit|địt|cc)(?![\p{L}\p{N}])",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    [HttpGet("san-pham/{productId}")]
    public async Task<IActionResult> GetByProduct(int productId)
    {
        var list = await _db.Reviews.Include(r => r.User)
            .Where(r => r.ProductId == productId && r.DaDuyet)
            .OrderByDescending(r => r.NgayDanhGia)
            .Select(r => new { r.ReviewId, r.SoSao, r.NoiDung, r.NgayDanhGia, TenNguoiDanhGia = r.User.HoTen, r.PhanHoi, r.NgayPhanHoi, r.HinhAnh })
            .ToListAsync();
        return Ok(list);
    }
    
    [HttpGet("can-review/{productId}")]
    [Authorize]
    public async Task<IActionResult> CanReview(int productId)
    {
        var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var hasBought = await _db.Orders
            .Include(o => o.OrderDetails)
            .AnyAsync(o => o.UserId == userId && o.TrangThai == OrderStatus.DaGiao && o.OrderDetails.Any(d => d.ProductId == productId));
        var daDanhGia = await _db.Reviews.AnyAsync(r => r.UserId == userId && r.ProductId == productId);
        return Ok(new { canReview = hasBought && !daDanhGia, daMua = hasBought, daDanhGia });
    }
    [HttpGet]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> GetAll()
    {
        var list = await _db.Reviews
            .Include(r => r.User)
            .Include(r => r.Product)
            .OrderByDescending(r => r.NgayDanhGia)
            .Select(r => new { 
                r.ReviewId, 
                r.SoSao, 
                r.NoiDung, 
                r.NgayDanhGia, 
                r.DaDuyet,
                TenNguoiDanhGia = r.User.HoTen,
                TenSanPham = r.Product.TenSP,
                r.PhanHoi,
                r.NgayPhanHoi,
                r.HinhAnh
            })
            .ToListAsync();
        return Ok(list);
    }
    [HttpPost]
    [Authorize(Roles = "KhachHang")]
    public async Task<IActionResult> Create(ReviewCreateDto dto)
    {
        var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        
        var hasBought = await _db.Orders
            .Include(o => o.OrderDetails)
            .AnyAsync(o => o.UserId == userId && o.TrangThai == OrderStatus.DaGiao && o.OrderDetails.Any(d => d.ProductId == dto.ProductId));
            
        if (!hasBought)
        {
            return BadRequest(new { message = "Bạn chỉ có thể đánh giá sản phẩm sau khi đã mua và nhận hàng thành công." });
        }
        if (dto.SoSao < 1 || dto.SoSao > 5) return BadRequest(new { message = "Số sao phải từ 1 đến 5." });
        dto.NoiDung = dto.NoiDung?.Trim();
        if (dto.NoiDung?.Length > 1000) return BadRequest(new { message = "Nhận xét tối đa 1000 ký tự." });
        // Mỗi khách đánh giá mỗi sản phẩm một lần
        if (await _db.Reviews.AnyAsync(r => r.UserId == userId && r.ProductId == dto.ProductId))
            return BadRequest(new { message = "Bạn đã đánh giá sản phẩm này rồi." });
        // Chỉ nhận ảnh đã tải lên qua hệ thống, không nhận đường dẫn tuỳ ý
        if (dto.HinhAnh != null && !dto.HinhAnh.StartsWith("/images/reviews/")) dto.HinhAnh = null;

        var containsBadWord = !string.IsNullOrWhiteSpace(dto.NoiDung) && TuNhayCam.IsMatch(dto.NoiDung);

        var review = new Review
        {
            ProductId = dto.ProductId,
            UserId = userId,
            SoSao = dto.SoSao,
            NoiDung = dto.NoiDung,
            DaDuyet = !containsBadWord,
            HinhAnh = dto.HinhAnh
        };
        _db.Reviews.Add(review);
        _db.UserBehaviors.Add(new UserBehavior
        {
            UserId = userId,
            ProductId = dto.ProductId,
            LoaiHanhVi = BehaviorType.DanhGia,
            GiaTri = 2
        });
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Bấm gửi 2 lần thật nhanh: cả hai cùng qua bước kiểm tra ở trên, chỉ mục duy nhất (UserId, ProductId) chặn lần sau
            return BadRequest(new { message = "Bạn đã đánh giá sản phẩm này rồi." });
        }
        if (containsBadWord)return Ok(new { message = "Đánh giá của bạn chứa từ ngữ nhạy cảm và đang được chờ duyệt." });
        return Ok(review);
    }
    [HttpPut("{id}/duyet")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> Duyet(int id)
    {
        var r = await _db.Reviews.FindAsync(id);
        if (r == null) return NotFound();
        r.DaDuyet = true;
        await _db.SaveChangesAsync();
        return Ok(r);
    }
    
    [HttpPut("{id}/phan-hoi")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> Reply(int id, [FromBody] string noiDungPhanHoi)
    {
        var r = await _db.Reviews.FindAsync(id);
        if (r == null) return NotFound();
        r.PhanHoi = noiDungPhanHoi;
        r.NgayPhanHoi = DateTime.Now;
        await _db.SaveChangesAsync();
        return Ok(r);
    }
    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> Delete(int id)
    {
        var r = await _db.Reviews.FindAsync(id);
        if (r == null) return NotFound();
        _db.Reviews.Remove(r);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}