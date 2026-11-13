using Backend.API.Data;
using Backend.API.DTOs;
using Backend.API.Models;
using Backend.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Controllers;
[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<ProductsController> _logger;
    public ProductsController(AppDbContext db, ILogger<ProductsController> logger)
    {
        _db = db;
        _logger = logger;
    }
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? keyword,
        [FromQuery] int? categoryId,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] string? sortOrder,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] bool ghiNhan = true)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _db.Products.Include(p => p.Category).Include(p => p.Supplier)
            .Include(p => p.Reviews)
            .Where(p => p.TrangThai)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(p => p.TenSP.Contains(keyword));
        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId
                || p.Category.DanhMucChaId == categoryId);
        if (minPrice.HasValue)
            query = query.Where(p => p.Gia >= minPrice.Value);
        if (maxPrice.HasValue)
            query = query.Where(p => p.Gia <= maxPrice.Value);
        var total = await query.CountAsync();
        
        query = sortOrder switch
        {
            "name_asc" => query.OrderBy(p => p.TenSP),
            "name_desc" => query.OrderByDescending(p => p.TenSP),
            "price_asc" => query.OrderBy(p => p.Gia),
            "price_desc" => query.OrderByDescending(p => p.Gia),
            "oldest" => query.OrderBy(p => p.NgayTao),
            _ => query.OrderByDescending(p => p.NgayTao), // default "newest"
        };
        
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ProductViewDto
            {
                ProductId = p.ProductId,
                MaSP = p.MaSP,
                TenSP = p.TenSP,
                MoTa = p.MoTa,
                ThongSoKyThuat = p.ThongSoKyThuat,
                Gia = p.Gia,
                HinhAnh = p.HinhAnh,
                TrangThai = p.TrangThai,
                CategoryId = p.CategoryId,
                TenDanhMuc = p.Category.TenDanhMuc,
                TenNCC = p.Supplier.TenNCC,
                SoLuongTon = p.Inventories.Where(i => i.ChiNhanh.TrangThai == TrangThaiChiNhanh.HoatDong).Sum(i => (int?)i.SoLuongTon) ?? 0,
                DiemDanhGiaTB = p.Reviews.Any() ? p.Reviews.Average(r => r.SoSao) : 0
            })
            .ToListAsync();
            
        // Ghi hành vi "tìm kiếm" cho gợi ý: chỉ khi khách thật sự tìm (không phải gợi ý lúc đang gõ),
        // chỉ trang đầu và 5 kết quả liên quan nhất để tránh dữ liệu nhiễu
        if (ghiNhan && page == 1 && !string.IsNullOrWhiteSpace(keyword) && User.Identity?.IsAuthenticated == true)
        {
            var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(userIdStr, out int userId))
            {
                var itemIds = items.Take(5).Select(x => x.ProductId).ToList();
                foreach (var pid in itemIds)
                {
                    _db.UserBehaviors.Add(new UserBehavior
                    {
                        UserId = userId,
                        ProductId = pid,
                        LoaiHanhVi = BehaviorType.TimKiem,
                        GiaTri = 1
                    });
                }
                await _db.SaveChangesAsync();
            }
        }
        
        return Ok(new { total, page, pageSize, items });
    }
    public static string MaSPMacDinh(int productId) => $"SP{productId:0000}";

    // Sản phẩm phải thuộc danh mục cuối (không có danh mục con) và nhà cung cấp có thật
    private async Task<string?> KiemTraDanhMucNccAsync(int categoryId, int supplierId)
    {
        if (!await _db.Categories.AnyAsync(c => c.CategoryId == categoryId)) return "Danh mục không tồn tại.";
        if (await _db.Categories.AnyAsync(c => c.DanhMucChaId == categoryId)) return "Hãy chọn danh mục con (danh mục này đang có danh mục con).";
        if (!await _db.Suppliers.AnyAsync(s => s.SupplierId == supplierId)) return "Nhà cung cấp không tồn tại.";
        return null;
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var p = await _db.Products.AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Supplier)
            // Chỉ trả tồn kho của chi nhánh đang hoạt động (khách chọn chi nhánh ở trang chi tiết)
            .Include(x => x.Inventories.Where(i => i.ChiNhanh.TrangThai == TrangThaiChiNhanh.HoatDong)).ThenInclude(i => i.ChiNhanh)
            .Include(x => x.Reviews.Where(r => r.DaDuyet)).ThenInclude(r => r.User)
            .Include(x => x.ProductImages)
            .FirstOrDefaultAsync(x => x.ProductId == id);
        if (p == null) return NotFound();
        // API công khai: chỉ đánh giá đã duyệt, và người đánh giá chỉ còn họ tên (không lộ email, SĐT, địa chỉ)
        foreach (var r in p.Reviews) r.User = new User { HoTen = r.User.HoTen };
        return Ok(p);
    }
    [HttpPost]
    [Authorize(Roles = "Admin,NhanVienKho")]
    public async Task<IActionResult> Create(ProductCreateDto dto)
    {
        if (dto.Gia < 0) return BadRequest(new { message = "Giá sản phẩm không được là số âm." });
        if (dto.SoLuongTonBanDau < 0) return BadRequest(new { message = "Số lượng tồn kho ban đầu không được là số âm." });
        if (dto.HanSuDung.HasValue && dto.HanSuDung.Value.Date < DateTime.Today)
            return BadRequest(new { message = "Hạn sử dụng phải từ hôm nay trở đi." });
        if (await KiemTraDanhMucNccAsync(dto.CategoryId, dto.SupplierId) is string loiDm) return BadRequest(new { message = loiDm });
        var maSP = string.IsNullOrWhiteSpace(dto.MaSP) ? null : dto.MaSP.Trim();
        if (maSP != null && await _db.Products.AnyAsync(p => p.MaSP == maSP))
            return BadRequest(new { message = $"Mã sản phẩm {maSP} đã tồn tại." });

        // Tồn kho ban đầu nhập vào chi nhánh được chọn; nhân viên đã gán chi nhánh thì luôn là chi nhánh của mình
        var phamVi = await PhamViChiNhanh.LayAsync(_db, User);
        var chiNhanhId = phamVi ?? dto.ChiNhanhId ?? await _db.ChiNhanhs.OrderBy(c => c.ChiNhanhId).Select(c => c.ChiNhanhId).FirstAsync();
        if (!await _db.ChiNhanhs.AnyAsync(c => c.ChiNhanhId == chiNhanhId))
            return BadRequest(new { message = "Chi nhánh không tồn tại." });

        var product = new Product
        {
            MaSP = maSP,
            TenSP = dto.TenSP,
            MoTa = dto.MoTa,
            ThongSoKyThuat = dto.ThongSoKyThuat,
            HuongDanSuDung = dto.HuongDanSuDung,
            HanSuDung = dto.HanSuDung,
            BaoHanhThang = dto.BaoHanhThang,
            Gia = dto.Gia,
            HinhAnh = dto.HinhAnh,
            CategoryId = dto.CategoryId,
            SupplierId = dto.SupplierId,
            TrangThai = dto.TrangThai
        };
        _db.Products.Add(product);
        await _db.SaveChangesAsync();
        product.MaSP ??= MaSPMacDinh(product.ProductId);
        _db.Inventories.Add(new Inventory
        {
            ProductId = product.ProductId,
            ChiNhanhId = chiNhanhId,
            SoLuongTon = dto.SoLuongTonBanDau,
            SoLuongToiThieu = 5
        });
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = product.ProductId }, product);
    }
    [HttpPut("{id}")]
    [Authorize(Roles = "Admin,NhanVienKho")]
    public async Task<IActionResult> Update(int id, ProductUpdateDto dto)
    {
        if (dto.Gia < 0) return BadRequest(new { message = "Giá sản phẩm không được là số âm." });
        
        var p = await _db.Products.FindAsync(id);
        if (p == null) return NotFound();
        if (await KiemTraDanhMucNccAsync(dto.CategoryId, dto.SupplierId) is string loiDm) return BadRequest(new { message = loiDm });
        if (!string.IsNullOrWhiteSpace(dto.MaSP))
        {
            var maSP = dto.MaSP.Trim();
            if (await _db.Products.AnyAsync(x => x.MaSP == maSP && x.ProductId != id))
                return BadRequest(new { message = $"Mã sản phẩm {maSP} đã được dùng cho sản phẩm khác." });
            p.MaSP = maSP;
        }
        p.TenSP = dto.TenSP;
        p.MoTa = dto.MoTa;
        p.ThongSoKyThuat = dto.ThongSoKyThuat;
        p.HuongDanSuDung = dto.HuongDanSuDung;
        p.HanSuDung = dto.HanSuDung;
        p.BaoHanhThang = dto.BaoHanhThang;
        p.Gia = dto.Gia;
        p.HinhAnh = dto.HinhAnh;
        p.CategoryId = dto.CategoryId;
        p.SupplierId = dto.SupplierId;
        p.TrangThai = dto.TrangThai;
        // Khoá lạc quan: so RowVersion lúc mở form với giá trị trong CSDL khi lưu.
        // Nếu người khác đã lưu trước, câu UPDATE ... WHERE RowVersion = @cu không khớp dòng nào -> báo 409, không ghi đè.
        if (!Services.KhoaLacQuan.GanPhienBanGoc(_db.Entry(p), dto.RowVersion))
            return BadRequest(new { message = "Phiên bản dữ liệu không hợp lệ, vui lòng tải lại trang." });
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Sản phẩm vừa được người khác cập nhật. Vui lòng tải lại trang để xem dữ liệu mới rồi sửa lại." });
        }
        return Ok(p);
    }
    // Thêm nhiều ảnh phụ cho 1 sản phẩm (khác ảnh đại diện HinhAnh)
    [HttpPost("{id}/anh")]
    [Authorize(Roles = "Admin,NhanVienKho")]
    public async Task<IActionResult> ThemAnh(int id, [FromBody] List<string> urls)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null) return NotFound();
        foreach (var url in urls)
        {
            if (string.IsNullOrWhiteSpace(url)) continue;
            _db.ProductImages.Add(new ProductImage { ProductId = id, Url = url, IsMain = false });
        }
        await _db.SaveChangesAsync();
        var images = await _db.ProductImages.Where(i => i.ProductId == id).ToListAsync();
        return Ok(images);
    }
    [HttpDelete("anh/{imageId}")]
    [Authorize(Roles = "Admin,NhanVienKho")]
    public async Task<IActionResult> XoaAnh(int imageId)
    {
        var img = await _db.ProductImages.FindAsync(imageId);
        if (img == null) return NotFound();
        _db.ProductImages.Remove(img);
        await _db.SaveChangesAsync();
        return NoContent();
    }
    // Thống kê chi tiết theo từng sản phẩm
    [HttpGet("{id}/thongke")]
    [Authorize(Roles = "Admin,NhanVienKho,NhanVienCSKH")]
    public async Task<IActionResult> ThongKeSanPham(int id)
    {
        var p = await _db.Products.Include(x => x.Inventories).Include(x => x.Reviews)
            .FirstOrDefaultAsync(x => x.ProductId == id);
        if (p == null) return NotFound();
        var details = await _db.OrderDetails.Include(d => d.Order)
            .Where(d => d.ProductId == id && d.Order.TrangThai != OrderStatus.DaHuy)
            .ToListAsync();
        var dto = new ProductThongKeDto
        {
            ProductId = p.ProductId,
            TenSP = p.TenSP,
            TongSoLuongDaBan = details.Sum(d => d.SoLuong),
            TongDoanhThu = details.Sum(d => d.SoLuong * d.DonGia),
            SoLuongTonKho = p.Inventories.Sum(i => i.SoLuongTon),
            SoDonHang = details.Select(d => d.OrderId).Distinct().Count(),
            DiemDanhGiaTB = p.Reviews.Any() ? p.Reviews.Average(r => r.SoSao) : 0,
            SoLuongDanhGia = p.Reviews.Count
        };
        return Ok(dto);
    }
    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin,NhanVienKho")]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null) return NotFound();
        try 
        {
            var inv = await _db.Inventories.Where(i => i.ProductId == p.ProductId).ToListAsync();
            if (inv.Any()) _db.Inventories.RemoveRange(inv);
            var images = await _db.ProductImages.Where(i => i.ProductId == p.ProductId).ToListAsync();
            if (images.Any()) _db.ProductImages.RemoveRange(images);
            var promotions = await _db.ProductPromotions.Where(pr => pr.ProductId == p.ProductId).ToListAsync();
            if (promotions.Any()) _db.ProductPromotions.RemoveRange(promotions);
            var behaviors = await _db.UserBehaviors.Where(b => b.ProductId == p.ProductId).ToListAsync();
            if (behaviors.Any()) _db.UserBehaviors.RemoveRange(behaviors);
            _db.Products.Remove(p);
            await _db.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            // Bỏ các lệnh xoá đang chờ (nếu không, lần lưu dưới lại chạy chúng và lỗi tiếp), rồi chỉ ẩn sản phẩm
            _db.ChangeTracker.Clear();
            p = (await _db.Products.FindAsync(id))!;
            p.TrangThai = false;
            await _db.SaveChangesAsync();
            return BadRequest(new { message = "Sản phẩm đã phát sinh giao dịch (đơn hàng, đánh giá) nên không thể xóa hoàn toàn. Hệ thống đã tự động chuyển sang trạng thái Ẩn." });
        }
    }
    [HttpPost("{id}/xem")]
    [Authorize]
    public async Task<IActionResult> GhiNhanXem(int id)
    {
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        if (!await _db.Products.AnyAsync(p => p.ProductId == id)) return NotFound();
        _db.UserBehaviors.Add(new UserBehavior
        {
            UserId = userId,
            ProductId = id,
            LoaiHanhVi = BehaviorType.Xem,
            GiaTri = 1
        });
        await _db.SaveChangesAsync();
        return Ok();
    }

    // Ghi hành vi "thêm vào giỏ hàng" (giỏ hàng lưu ở phía web/app nên client gọi API này khi khách bấm thêm).
    // Một khách thêm cùng sản phẩm nhiều lần trong ngày chỉ tính một lần để không thổi phồng mức quan tâm.
    [HttpPost("{id}/gio-hang")]
    [Authorize]
    public async Task<IActionResult> GhiNhanGioHang(int id)
    {
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        if (!await _db.Products.AnyAsync(p => p.ProductId == id)) return NotFound();
        var homNay = DateTime.Today;
        var daGhi = await _db.UserBehaviors.AnyAsync(b => b.UserId == userId && b.ProductId == id
            && b.LoaiHanhVi == BehaviorType.ThemGioHang && b.ThoiGian >= homNay);
        if (!daGhi)
        {
            _db.UserBehaviors.Add(new UserBehavior
            {
                UserId = userId,
                ProductId = id,
                LoaiHanhVi = BehaviorType.ThemGioHang,
                GiaTri = 2
            });
            await _db.SaveChangesAsync();
        }
        return Ok();
    }

    // Gợi ý ở trang chi tiết sản phẩm: khách đã đăng nhập -> Top-K cá nhân (bỏ qua sản phẩm đang xem),
    // khách vãng lai -> sản phẩm thường được quan tâm cùng sản phẩm đang xem
    [HttpGet("recommendations")]
    public async Task<IActionResult> GetRecommendations([FromServices] Services.RecommendationService recService,
        [FromQuery] int? productId = null, [FromQuery] int k = 4)
    {
        k = Math.Clamp(k, 1, 20);
        if (int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out int userId))
        {
            var caNhan = await recService.GetTopKForUserAsync(userId, k, productId);
            await recService.GhiNhatKyAsync(userId, caNhan.Select(p => p.ProductId));
            return Ok(caNhan);
        }
        // Khách vãng lai: gợi ý sản phẩm thường được quan tâm cùng sản phẩm đang xem, thiếu thì cùng danh mục, rồi bán chạy
        if (productId.HasValue) return Ok(await recService.GoiYTheoSanPhamAsync(productId.Value, k));
        return Ok(await recService.BanChayAsync(k));
    }

    [HttpGet("featured")]
    public async Task<IActionResult> GetFeatured([FromQuery] int limit = 8)
    {
        var featured = await _db.Products
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .Include(p => p.Reviews)
            .Where(p => p.TrangThai)
            .Select(p => new
            {
                Product = p,
                AverageRating = p.Reviews.Any() ? p.Reviews.Average(r => (double?)r.SoSao) ?? 0 : 0,
                TotalSold = _db.OrderDetails.Where(od => od.ProductId == p.ProductId).Sum(od => (int?)od.SoLuong) ?? 0
            })
            .OrderByDescending(x => x.AverageRating)
            .ThenByDescending(x => x.TotalSold)
            .Take(limit)
            .Select(x => new ProductViewDto
            {
                ProductId = x.Product.ProductId,
                MaSP = x.Product.MaSP,
                TenSP = x.Product.TenSP,
                MoTa = x.Product.MoTa,
                ThongSoKyThuat = x.Product.ThongSoKyThuat,
                Gia = x.Product.Gia,
                HinhAnh = x.Product.HinhAnh,
                TrangThai = x.Product.TrangThai,
                CategoryId = x.Product.CategoryId,
                TenDanhMuc = x.Product.Category.TenDanhMuc,
                TenNCC = x.Product.Supplier.TenNCC,
                SoLuongTon = x.Product.Inventories.Where(i => i.ChiNhanh.TrangThai == TrangThaiChiNhanh.HoatDong).Sum(i => (int?)i.SoLuongTon) ?? 0,
                DiemDanhGiaTB = x.AverageRating
            })
            .ToListAsync();

        return Ok(new { items = featured });
    }
}