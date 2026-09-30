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
    private readonly Backend.API.Services.EmailService _emailService;

    public WarrantyController(AppDbContext context, IWebHostEnvironment env, Backend.API.Services.EmailService emailService)
    {
        _context = context;
        _env = env;
        _emailService = emailService;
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

                    var ext = Path.GetExtension(file.FileName).ToLower();
                    var isVideo = ext == ".mp4" || ext == ".webm" || ext == ".mov" || ext == ".avi";

                    var media = new WarrantyMedia
                    {
                        RequestId = request.RequestId,
                        FilePath = "/uploads/warranties/" + uniqueFileName,
                        MediaType = isVideo ? WarrantyMediaType.Video : WarrantyMediaType.Image,
                        NgayTao = now
                    };
                    _context.WarrantyMedias.Add(media);
                }
            }
            await _context.SaveChangesAsync();
        }

        return Ok(new { message = "Gửi yêu cầu thành công", requestId = request.RequestId });
    }

    [HttpGet("requests")]
    public async Task<IActionResult> GetMyRequests()
    {
        var userId = GetCurrentUserId();
        if (userId == 0) return Unauthorized();

        var requests = await _context.WarrantyRequests
            .Include(r => r.OrderDetail).ThenInclude(od => od.Product)
            .Include(r => r.WarrantyMedias)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.NgayTao)
            .Select(r => new
            {
                RequestId = r.RequestId,
                Product = new {
                    TenSP = r.OrderDetail.Product.TenSP,
                    HinhAnh = r.OrderDetail.Product.HinhAnh
                },
                LoaiYeuCau = r.LoaiYeuCau,
                VanDeGapPhai = r.VanDeGapPhai,
                MoTaChiTiet = r.MoTaChiTiet,
                TrangThai = r.TrangThai,
                LyDoTuChoi = r.LyDoTuChoi,
                NgayTao = r.NgayTao,
                NgayCapNhat = r.NgayCapNhat,
                Medias = r.WarrantyMedias.Select(m => new { m.FilePath, m.MediaType })
            }).ToListAsync();

        return Ok(requests);
    }

    [HttpGet("admin/requests")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> GetAllRequests([FromQuery] string? status)
    {
        var query = _context.WarrantyRequests
            .Include(r => r.User)
            .Include(r => r.OrderDetail).ThenInclude(od => od.Product)
            .Include(r => r.WarrantyMedias)
            .AsQueryable();

        if (!string.IsNullOrEmpty(status))
        {
            query = query.Where(r => r.TrangThai == status);
        }

        var result = await query.OrderByDescending(r => r.NgayTao).Select(r => new
        {
            RequestId = r.RequestId,
            User = new {
                HoTen = r.User.HoTen,
                SoDienThoai = r.User.SDT,
                Email = r.User.Email
            },
            Product = new {
                TenSP = r.OrderDetail.Product.TenSP,
                HinhAnh = r.OrderDetail.Product.HinhAnh
            },
            LoaiYeuCau = r.LoaiYeuCau,
            VanDeGapPhai = r.VanDeGapPhai,
            MoTaChiTiet = r.MoTaChiTiet,
            TrangThai = r.TrangThai,
            LyDoTuChoi = r.LyDoTuChoi,
            NgayTao = r.NgayTao,
            NgayCapNhat = r.NgayCapNhat,
            Medias = r.WarrantyMedias.Select(m => new { m.FilePath, m.MediaType })
        }).ToListAsync();

        return Ok(result);
    }

    [HttpPut("admin/requests/{id}/status")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] WarrantyUpdateStatusDto dto)
    {
        var request = await _context.WarrantyRequests.FindAsync(id);
        if (request == null) return NotFound("Không tìm thấy yêu cầu.");

        if (dto.TrangThai == WarrantyRequestStatus.TuChoi && string.IsNullOrEmpty(dto.LyDoTuChoi))
        {
            return BadRequest("Phải nhập lý do từ chối.");
        }

        request.TrangThai = dto.TrangThai;
        if (dto.TrangThai == WarrantyRequestStatus.TuChoi)
        {
            request.LyDoTuChoi = dto.LyDoTuChoi;
        }
        else
        {
            // Nếu không phải từ chối thì xóa lý do từ chối cũ nếu có
            request.LyDoTuChoi = null;
        }
        
        request.NgayCapNhat = DateTime.Now;
        await _context.SaveChangesAsync();

        // Send Email notification
        var user = await _context.Users.FindAsync(request.UserId);
        if (user != null && !string.IsNullOrEmpty(user.Email))
        {
            string loaiYc = request.LoaiYeuCau == WarrantyRequestType.BaoHanh ? "Bảo hành" : "Đổi trả";
            string subject = $"Cập nhật trạng thái yêu cầu {loaiYc} #{request.RequestId}";
            string statusStr = "";
            switch (request.TrangThai)
            {
                case WarrantyRequestStatus.DangXuLy: statusStr = "Đang xử lý"; break;
                case WarrantyRequestStatus.DaDuyet: statusStr = "Đã duyệt"; break;
                case WarrantyRequestStatus.HoanThanh: statusStr = "Hoàn thành"; break;
                case WarrantyRequestStatus.TuChoi: statusStr = "Từ chối"; break;
                default: statusStr = request.TrangThai; break;
            }

            string body = $"<h3>Xin chào {user.HoTen},</h3>" +
                          $"<p>Yêu cầu <strong>{loaiYc}</strong> của bạn (Mã #{request.RequestId}) vừa được cập nhật trạng thái thành: <strong>{statusStr}</strong>.</p>";

            if (request.TrangThai == WarrantyRequestStatus.TuChoi && !string.IsNullOrEmpty(request.LyDoTuChoi))
            {
                body += $"<p><strong>Lý do:</strong> {request.LyDoTuChoi}</p>";
            }

            body += "<p>Vui lòng đăng nhập vào hệ thống để xem chi tiết.</p><p>Trân trọng,<br/>Đội ngũ MedEquip.</p>";

            await _emailService.SendEmailAsync(user.Email, subject, body);
        }

        return Ok(new { message = "Cập nhật thành công." });
    }
}

public class WarrantyUpdateStatusDto
{
    public string TrangThai { get; set; } = null!;
    public string? LyDoTuChoi { get; set; }
}

public class WarrantySubmitDto
{
    public int OrderDetailId { get; set; }
    public string LoaiYeuCau { get; set; } = null!;
    public string VanDeGapPhai { get; set; } = null!;
    public string MoTaChiTiet { get; set; } = null!;
    public IFormFileCollection? Images { get; set; }
}
