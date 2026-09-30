using Backend.API.Data;
using Backend.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Backend.API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class WarrantyController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IWebHostEnvironment _env;

    public WarrantyController(AppDbContext context, IWebHostEnvironment env)
    {
        _context = context;
        _env = env;
    }

    private int GetCurrentUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (idClaim != null && int.TryParse(idClaim.Value, out int id))
        {
            return id;
        }
        return 0;
    }

    [HttpGet("eligible-products")]
    public async Task<IActionResult> GetEligibleProducts()
    {
        var userId = GetCurrentUserId();
        if (userId == 0) return Unauthorized();

        var now = DateTime.Now;

        // Chỉ lấy các order detail của các đơn hàng đã giao thành công
        var eligibleOrderDetails = await _context.OrderDetails
            .Include(od => od.Product)
            .Include(od => od.Order)
            .Where(od => od.Order.UserId == userId && od.Order.TrangThai == OrderStatus.DaGiao && od.Order.NgayGiaoThanhCong != null)
            .Select(od => new
            {
                OrderDetailId = od.OrderDetailId,
                OrderId = od.OrderId,
                ProductId = od.ProductId,
                TenSP = od.Product.TenSP,
                HinhAnh = od.Product.HinhAnh,
                SoLuong = od.SoLuong,
                NgayGiao = od.Order.NgayGiaoThanhCong,
                BaoHanhThang = od.Product.BaoHanhThang,
                // Cho phép đổi trả trong vòng 15 ngày
                CoTheDoiTra = od.Order.NgayGiaoThanhCong.Value.AddDays(15) >= now,
                // Cho phép bảo hành trong hạn bảo hành
                CoTheBaoHanh = od.Product.BaoHanhThang > 0 && od.Order.NgayGiaoThanhCong.Value.AddMonths(od.Product.BaoHanhThang) >= now
            })
            .ToListAsync();

        // Lọc những sản phẩm có thể đổi trả hoặc bảo hành
        var result = eligibleOrderDetails.Where(x => x.CoTheDoiTra || x.CoTheBaoHanh).ToList();

        return Ok(result);
    }

    [HttpPost("requests")]
    public async Task<IActionResult> SubmitRequest([FromForm] WarrantySubmitDto dto)
    {
        var userId = GetCurrentUserId();
        if (userId == 0) return Unauthorized();

        // Kiểm tra OrderDetail có hợp lệ không
        var orderDetail = await _context.OrderDetails
            .Include(od => od.Order)
            .Include(od => od.Product)
            .FirstOrDefaultAsync(od => od.OrderDetailId == dto.OrderDetailId && od.Order.UserId == userId);

        if (orderDetail == null || orderDetail.Order.TrangThai != OrderStatus.DaGiao || orderDetail.Order.NgayGiaoThanhCong == null)
        {
            return BadRequest("Sản phẩm không hợp lệ hoặc chưa được giao.");
        }

        var now = DateTime.Now;
        if (dto.LoaiYeuCau == WarrantyRequestType.DoiTra)
        {
            if (orderDetail.Order.NgayGiaoThanhCong.Value.AddDays(15) < now)
                return BadRequest("Sản phẩm đã quá hạn đổi trả (15 ngày).");
        }
        else if (dto.LoaiYeuCau == WarrantyRequestType.BaoHanh)
        {
            if (orderDetail.Product.BaoHanhThang == 0 || orderDetail.Order.NgayGiaoThanhCong.Value.AddMonths(orderDetail.Product.BaoHanhThang) < now)
                return BadRequest("Sản phẩm đã hết hạn bảo hành.");
        }
        else
        {
            return BadRequest("Loại yêu cầu không hợp lệ.");
        }

        var request = new WarrantyRequest
        {
            UserId = userId,
            OrderDetailId = dto.OrderDetailId,
            LoaiYeuCau = dto.LoaiYeuCau,
            VanDeGapPhai = dto.VanDeGapPhai,
            MoTaChiTiet = dto.MoTaChiTiet,
            TrangThai = WarrantyRequestStatus.ChoDuyet,
            NgayTao = now
        };

        _context.WarrantyRequests.Add(request);
        await _context.SaveChangesAsync(); // Để lấy RequestId

        // Xử lý upload ảnh
        if (dto.Images != null && dto.Images.Count > 0)
        {
            var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "warranties");
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            foreach (var file in dto.Images)
            {
                if (file.Length > 0)
                {
                    var uniqueFileName = Guid.NewGuid().ToString() + "_" + file.FileName;
                    var filePath = Path.Combine(uploadsFolder, uniqueFileName);
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await file.CopyToAsync(stream);
                    }

                    var media = new WarrantyMedia
                    {
                        RequestId = request.RequestId,
                        FilePath = "/uploads/warranties/" + uniqueFileName,
                        MediaType = WarrantyMediaType.Image,
                        NgayTao = now
                    };
                    _context.WarrantyMedias.Add(media);
                }
            }
            await _context.SaveChangesAsync();
        }

        return Ok(new { message = "Gửi yêu cầu thành công", requestId = request.RequestId });
    }
}

public class WarrantySubmitDto
{
    public int OrderDetailId { get; set; }
    public string LoaiYeuCau { get; set; } = null!;
    public string VanDeGapPhai { get; set; } = null!;
    public string MoTaChiTiet { get; set; } = null!;
    public IFormFileCollection? Images { get; set; }
}
