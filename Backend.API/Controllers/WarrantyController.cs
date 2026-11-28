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
public partial class WarrantyController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IWebHostEnvironment _env;
    private readonly Backend.API.Services.EmailService _emailService;
    private readonly IConfiguration _config;

    public WarrantyController(AppDbContext context, IWebHostEnvironment env, Backend.API.Services.EmailService emailService, IConfiguration config)
    {
        _context = context;
        _env = env;
        _emailService = emailService;
        _config = config;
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

    [HttpGet("policy")]
    [AllowAnonymous]
    public IActionResult GetPolicy()
    {
        return Ok(new
        {
            WarrantyPolicy.SoNgayDoiTra,
            WarrantyPolicy.SoFileToiDa,
            DungLuongToiDaMoiFileMB = WarrantyPolicy.DungLuongToiDaMoiFile / (1024 * 1024)
        });
    }

    // Tất cả sản phẩm khách đã nhận, kèm thời hạn đổi trả / bảo hành còn lại
    [HttpGet("eligible-products")]
    public async Task<IActionResult> GetEligibleProducts()
    {
        var userId = GetCurrentUserId();
        if (userId == 0) return Unauthorized();

        var now = DateTime.Now;

        var orderDetails = await _context.OrderDetails
            .Include(od => od.Product)
            .Include(od => od.Order)
            .Where(od => od.Order.UserId == userId && od.Order.TrangThai == OrderStatus.DaGiao)
            .OrderByDescending(od => od.Order.NgayGiaoThanhCong ?? od.Order.NgayDat)
            .ToListAsync();

        var detailIds = orderDetails.Select(od => od.OrderDetailId).ToList();
        var openRequests = await _context.WarrantyRequests
            .Where(r => detailIds.Contains(r.OrderDetailId) && WarrantyPolicy.TrangThaiDangMo.Contains(r.TrangThai))
            .Select(r => new { r.OrderDetailId, r.RequestId })
            .ToListAsync();

        var result = orderDetails.Select(od =>
        {
            var t = WarrantyPolicy.TinhThoiHan(WarrantyPolicy.NgayNhanHang(od.Order)!.Value, od.Product.BaoHanhThang, now);
            var dangMo = openRequests.FirstOrDefault(r => r.OrderDetailId == od.OrderDetailId);
            return new
            {
                od.OrderDetailId,
                od.OrderId,
                od.ProductId,
                od.Product.TenSP,
                od.Product.HinhAnh,
                od.SoLuong,
                NgayMua = od.Order.NgayDat,
                NgayGiao = t.NgayNhanHang,
                t.SoNgayDaSuDung,
                t.BaoHanhThang,
                t.HanDoiTra,
                t.SoNgayConDoiTra,
                t.HanBaoHanh,
                t.SoNgayConBaoHanh,
                CoTheDoiTra = t.ConHanDoiTra,
                CoTheBaoHanh = t.ConHanBaoHanh,
                YeuCauDangMoId = dangMo?.RequestId
            };
        }).ToList();

        return Ok(result);
    }

    [HttpPost("requests")]
    [RequestSizeLimit(200 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 200 * 1024 * 1024)]
    public async Task<IActionResult> SubmitRequest([FromForm] WarrantySubmitDto dto)
    {
        var userId = GetCurrentUserId();
        if (userId == 0) return Unauthorized();

        // Kiểm tra OrderDetail có hợp lệ không
        var orderDetail = await _context.OrderDetails
            .Include(od => od.Order)
            .Include(od => od.Product)
            .FirstOrDefaultAsync(od => od.OrderDetailId == dto.OrderDetailId && od.Order.UserId == userId);

        var ngayNhan = orderDetail == null ? null : WarrantyPolicy.NgayNhanHang(orderDetail.Order);
        if (orderDetail == null || ngayNhan == null)
        {
            return BadRequest("Sản phẩm không hợp lệ hoặc chưa được giao.");
        }

        var now = DateTime.Now;
        var t = WarrantyPolicy.TinhThoiHan(ngayNhan.Value, orderDetail.Product.BaoHanhThang, now);
        if (dto.LoaiYeuCau == WarrantyRequestType.DoiTra)
        {
            if (!t.ConHanDoiTra)
                return BadRequest($"Sản phẩm đã quá hạn đổi trả ({WarrantyPolicy.SoNgayDoiTra} ngày kể từ ngày nhận hàng, đã nhận được {t.SoNgayDaSuDung} ngày).");
        }
        else if (dto.LoaiYeuCau == WarrantyRequestType.BaoHanh)
        {
            if (t.BaoHanhThang == 0)
                return BadRequest("Sản phẩm này không áp dụng bảo hành.");
            if (!t.ConHanBaoHanh)
                return BadRequest($"Sản phẩm đã hết hạn bảo hành (hết hạn ngày {t.HanBaoHanh:dd/MM/yyyy}).");
        }
        else
        {
            return BadRequest("Loại yêu cầu không hợp lệ.");
        }

        if (string.IsNullOrWhiteSpace(dto.VanDeGapPhai) || string.IsNullOrWhiteSpace(dto.MoTaChiTiet))
            return BadRequest("Vui lòng chọn vấn đề gặp phải và mô tả chi tiết.");

        var daCoYeuCau = await _context.WarrantyRequests.AnyAsync(r =>
            r.OrderDetailId == dto.OrderDetailId && WarrantyPolicy.TrangThaiDangMo.Contains(r.TrangThai));
        if (daCoYeuCau)
            return BadRequest("Sản phẩm này đang có yêu cầu hỗ trợ chưa xử lý xong. Vui lòng theo dõi trong Lịch sử Bảo hành.");

        var files = dto.Images?.Where(f => f.Length > 0).ToList() ?? new List<IFormFile>();
        if (files.Count > WarrantyPolicy.SoFileToiDa)
            return BadRequest($"Chỉ được tải lên tối đa {WarrantyPolicy.SoFileToiDa} file.");
        foreach (var file in files)
        {
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!WarrantyPolicy.DuoiAnhHopLe.Contains(ext) && !WarrantyPolicy.DuoiVideoHopLe.Contains(ext))
                return BadRequest($"File \"{Path.GetFileName(file.FileName)}\" không đúng định dạng ảnh/video cho phép.");
            if (file.Length > WarrantyPolicy.DungLuongToiDaMoiFile)
                return BadRequest($"File \"{Path.GetFileName(file.FileName)}\" vượt quá {WarrantyPolicy.DungLuongToiDaMoiFile / (1024 * 1024)}MB.");
            if (WarrantyPolicy.DuoiAnhHopLe.Contains(ext) && !Backend.API.Services.KiemTraFile.LaAnhThat(file))
                return BadRequest($"File \"{Path.GetFileName(file.FileName)}\" không phải là ảnh thật.");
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

        // Xử lý upload ảnh / video
        if (files.Count > 0)
        {
            var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "warranties");
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            foreach (var file in files)
            {
                // Không dùng tên file gốc của người dùng để tránh ký tự lạ / đường dẫn
                var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                var uniqueFileName = Guid.NewGuid().ToString() + ext;
                var filePath = Path.Combine(uploadsFolder, uniqueFileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                var media = new WarrantyMedia
                {
                    RequestId = request.RequestId,
                    FilePath = "/uploads/warranties/" + uniqueFileName,
                    MediaType = WarrantyPolicy.DuoiVideoHopLe.Contains(ext) ? WarrantyMediaType.Video : WarrantyMediaType.Image,
                    NgayTao = now
                };
                _context.WarrantyMedias.Add(media);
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

        // Nơi nhận hàng đổi trả: chi nhánh đã bán đơn hàng, chưa gán chi nhánh (hoặc thiếu địa chỉ) thì gửi về trụ sở
        var hd = _config.GetSection("HoaDon");
        string tenTruSo = hd["TenNguoiBan"] ?? "MedEquip", diaChiTruSo = hd["DiaChi"] ?? "", sdtTruSo = hd["DienThoai"] ?? "";

        var requests = await _context.WarrantyRequests
            .Include(r => r.OrderDetail).ThenInclude(od => od.Product)
            .Include(r => r.WarrantyMedias)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.NgayTao)
            .Select(r => new
            {
                RequestId = r.RequestId,
                OrderId = r.OrderDetail.OrderId,
                Product = new {
                    TenSP = r.OrderDetail.Product.TenSP,
                    HinhAnh = r.OrderDetail.Product.HinhAnh
                },
                LoaiYeuCau = r.LoaiYeuCau,
                VanDeGapPhai = r.VanDeGapPhai,
                MoTaChiTiet = r.MoTaChiTiet,
                TrangThai = r.TrangThai,
                LyDoTuChoi = r.LyDoTuChoi,
                GhiChuXuLy = r.GhiChuXuLy,
                NoiGuiHang = new
                {
                    Ten = r.OrderDetail.Order.ChiNhanh != null && r.OrderDetail.Order.ChiNhanh.DiaChi != null && r.OrderDetail.Order.ChiNhanh.DiaChi != ""
                        ? r.OrderDetail.Order.ChiNhanh.TenChiNhanh : tenTruSo,
                    DiaChi = r.OrderDetail.Order.ChiNhanh != null && r.OrderDetail.Order.ChiNhanh.DiaChi != null && r.OrderDetail.Order.ChiNhanh.DiaChi != ""
                        ? r.OrderDetail.Order.ChiNhanh.DiaChi : diaChiTruSo,
                    SDT = r.OrderDetail.Order.ChiNhanh != null && r.OrderDetail.Order.ChiNhanh.DiaChi != null && r.OrderDetail.Order.ChiNhanh.DiaChi != "" && r.OrderDetail.Order.ChiNhanh.SDT != null && r.OrderDetail.Order.ChiNhanh.SDT != ""
                        ? r.OrderDetail.Order.ChiNhanh.SDT : sdtTruSo
                },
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
            .Include(r => r.OrderDetail).ThenInclude(od => od.Order)
            .Include(r => r.WarrantyMedias)
            .AsQueryable();
        // Nhân viên đã gán chi nhánh chỉ xử lý yêu cầu của đơn hàng thuộc chi nhánh mình
        if (await Backend.API.Services.PhamViChiNhanh.LayAsync(_context, User) is int phamVi)
            query = query.Where(r => r.OrderDetail.Order.ChiNhanhId == phamVi);

        if (!string.IsNullOrEmpty(status))
        {
            query = query.Where(r => r.TrangThai == status);
        }

        var requests = await query.OrderByDescending(r => r.NgayTao).ToListAsync();
        var now = DateTime.Now;

        var result = requests.Select(r =>
        {
            var order = r.OrderDetail.Order;
            var ngayNhan = WarrantyPolicy.NgayNhanHang(order) ?? order.NgayDat;
            // Thời hạn tính tại thời điểm hiện tại và tại lúc khách gửi yêu cầu
            var hienTai = WarrantyPolicy.TinhThoiHan(ngayNhan, r.OrderDetail.Product.BaoHanhThang, now);
            var lucGui = WarrantyPolicy.TinhThoiHan(ngayNhan, r.OrderDetail.Product.BaoHanhThang, r.NgayTao);
            return new
            {
                r.RequestId,
                User = new {
                    r.User.UserId,
                    r.User.HoTen,
                    SoDienThoai = r.User.SDT,
                    r.User.Email
                },
                Product = new {
                    r.OrderDetail.Product.ProductId,
                    r.OrderDetail.Product.TenSP,
                    r.OrderDetail.Product.HinhAnh
                },
                Order = new {
                    order.OrderId,
                    NgayMua = order.NgayDat,
                    NgayGiao = ngayNhan,
                    CoNgayGiaoChinhXac = order.NgayGiaoThanhCong.HasValue,
                    r.OrderDetail.SoLuong,
                    r.OrderDetail.DonGia
                },
                ThoiHan = new {
                    hienTai.SoNgayDaSuDung,
                    SoNgayLucGui = lucGui.SoNgayDaSuDung,
                    hienTai.BaoHanhThang,
                    hienTai.HanDoiTra,
                    hienTai.ConHanDoiTra,
                    hienTai.SoNgayConDoiTra,
                    hienTai.HanBaoHanh,
                    hienTai.ConHanBaoHanh,
                    hienTai.SoNgayConBaoHanh,
                    // Yêu cầu có nằm trong thời hạn theo quy định tại lúc khách gửi hay không
                    HopLeLucGui = r.LoaiYeuCau == WarrantyRequestType.DoiTra ? lucGui.ConHanDoiTra : lucGui.ConHanBaoHanh
                },
                r.LoaiYeuCau,
                r.VanDeGapPhai,
                r.MoTaChiTiet,
                r.TrangThai,
                r.LyDoTuChoi,
                r.GhiChuXuLy,
                r.NgayTao,
                r.NgayCapNhat,
                Medias = r.WarrantyMedias.Select(m => new { m.FilePath, m.MediaType })
            };
        }).ToList();

        return Ok(result);
    }

    [HttpPut("admin/requests/{id}/status")]
    [Authorize(Roles = "Admin,NhanVienCSKH")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] WarrantyUpdateStatusDto dto)
    {
        var request = await _context.WarrantyRequests.FindAsync(id);
        if (request == null) return NotFound("Không tìm thấy yêu cầu.");
        if (await Backend.API.Services.PhamViChiNhanh.LayAsync(_context, User) is int phamVi
            && await _context.OrderDetails.Where(d => d.OrderDetailId == request.OrderDetailId).Select(d => d.Order.ChiNhanhId).FirstOrDefaultAsync() != phamVi)
            return StatusCode(403, new { message = "Yêu cầu thuộc đơn hàng của chi nhánh khác." });

        var trangThaiHopLe = new[] { WarrantyRequestStatus.ChoDuyet, WarrantyRequestStatus.DangXuLy, WarrantyRequestStatus.DaDuyet, WarrantyRequestStatus.TuChoi, WarrantyRequestStatus.HoanThanh };
        if (!trangThaiHopLe.Contains(dto.TrangThai))
        {
            return BadRequest("Trạng thái không hợp lệ.");
        }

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

        if (dto.GhiChuXuLy != null)
        {
            var ghiChu = dto.GhiChuXuLy.Trim();
            if (ghiChu.Length > 1000) return BadRequest("Ghi chú xử lý tối đa 1000 ký tự.");
            request.GhiChuXuLy = ghiChu.Length == 0 ? null : ghiChu;
        }

        request.NgayCapNhat = DateTime.Now;

        // Thông báo trên chuông của khách, bấm vào mở trang Lịch sử bảo hành & đổi trả đúng yêu cầu này
        var (tieuDeTb, noiDungTb) = SoanThongBao(request);
        if (tieuDeTb != null)
        {
            var orderId = await _context.OrderDetails.Where(d => d.OrderDetailId == request.OrderDetailId).Select(d => (int?)d.OrderId).FirstOrDefaultAsync();
            _context.Notifications.Add(new Notification
            {
                UserId = request.UserId,
                OrderId = orderId,
                WarrantyRequestId = request.RequestId,
                TieuDe = tieuDeTb,
                NoiDung = noiDungTb!
            });
        }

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

            string body = $"<h3>Xin chào {System.Net.WebUtility.HtmlEncode(user.HoTen)},</h3>" +
                          $"<p>Yêu cầu <strong>{loaiYc}</strong> của bạn (Mã #{request.RequestId}) vừa được cập nhật trạng thái thành: <strong>{statusStr}</strong>.</p>";

            if (request.TrangThai == WarrantyRequestStatus.TuChoi && !string.IsNullOrEmpty(request.LyDoTuChoi))
            {
                body += $"<p><strong>Lý do:</strong> {System.Net.WebUtility.HtmlEncode(request.LyDoTuChoi)}</p>";
            }

            if (!string.IsNullOrEmpty(request.GhiChuXuLy))
            {
                body += $"<p><strong>Ghi chú từ MedEquip:</strong> {System.Net.WebUtility.HtmlEncode(request.GhiChuXuLy)}</p>";
            }

            // Đổi trả vừa được duyệt: hướng dẫn khách gửi sản phẩm về chi nhánh bán hàng (chưa gán chi nhánh thì gửi về trụ sở)
            if (request.LoaiYeuCau == WarrantyRequestType.DoiTra && request.TrangThai == WarrantyRequestStatus.DaDuyet)
            {
                var chiNhanh = await _context.OrderDetails.Where(d => d.OrderDetailId == request.OrderDetailId)
                    .Select(d => d.Order.ChiNhanh).FirstOrDefaultAsync();
                var hd = _config.GetSection("HoaDon");
                var noiNhan = !string.IsNullOrWhiteSpace(chiNhanh?.DiaChi) ? chiNhanh!.TenChiNhanh : hd["TenNguoiBan"] ?? "MedEquip";
                var diaChi = !string.IsNullOrWhiteSpace(chiNhanh?.DiaChi) ? chiNhanh!.DiaChi : hd["DiaChi"];
                var sdt = !string.IsNullOrWhiteSpace(chiNhanh?.DiaChi) && !string.IsNullOrWhiteSpace(chiNhanh!.SDT) ? chiNhanh.SDT : hd["DienThoai"];
                var enc = (string? s) => System.Net.WebUtility.HtmlEncode(s ?? "");

                body += "<h4>Hướng dẫn gửi sản phẩm đổi trả</h4><ol>" +
                        "<li>Đóng gói sản phẩm kèm đầy đủ phụ kiện, hộp, sách hướng dẫn và quà tặng (nếu có).</li>" +
                        $"<li>Ghi rõ <strong>Mã yêu cầu #{request.RequestId}</strong> và số điện thoại của bạn bên ngoài gói hàng.</li>" +
                        $"<li>Gửi hoặc mang sản phẩm đến: <strong>{enc(noiNhan)}</strong><br/>Địa chỉ: {enc(diaChi)}" +
                        (string.IsNullOrWhiteSpace(sdt) ? "" : $"<br/>Điện thoại: {enc(sdt)}") + "</li>" +
                        $"<li>Vui lòng gửi trong vòng <strong>7 ngày</strong> kể từ khi nhận email này. Khi nhận được hàng, MedEquip sẽ kiểm tra và chuyển yêu cầu sang <em>Đang xử lý</em>.</li>" +
                        "</ol>";
            }

            body += "<p>Vui lòng đăng nhập vào hệ thống để xem chi tiết.</p><p>Trân trọng,<br/>Đội ngũ MedEquip.</p>";

            await _emailService.SendEmailAsync(user.Email, subject, body);
        }

        return Ok(new { message = "Cập nhật thành công." });
    }
}

public partial class WarrantyController
{
    // Nội dung thông báo cho khách theo trạng thái mới của yêu cầu (Chờ duyệt thì không báo)
    private static (string? TieuDe, string? NoiDung) SoanThongBao(WarrantyRequest r)
    {
        var loai = r.LoaiYeuCau == WarrantyRequestType.DoiTra ? "đổi trả" : "bảo hành";
        var id = r.RequestId;
        (string?, string?) kq = r.TrangThai switch
        {
            WarrantyRequestStatus.DaDuyet => r.LoaiYeuCau == WarrantyRequestType.DoiTra
                ? ($"Yêu cầu đổi trả #{id} đã được duyệt", $"Yêu cầu đổi trả #{id} đã được duyệt. Bấm để xem hướng dẫn gửi sản phẩm về chi nhánh.")
                : ($"Yêu cầu bảo hành #{id} đã được duyệt", $"Yêu cầu bảo hành #{id} đã được duyệt. Bấm để xem chi tiết."),
            WarrantyRequestStatus.DangXuLy => ($"Yêu cầu {loai} #{id} đang được xử lý", $"MedEquip đang xử lý yêu cầu {loai} #{id} của bạn."),
            WarrantyRequestStatus.HoanThanh => ($"Yêu cầu {loai} #{id} đã hoàn thành", $"Yêu cầu {loai} #{id} đã được xử lý xong. Cảm ơn bạn đã tin dùng MedEquip."),
            WarrantyRequestStatus.TuChoi => ($"Yêu cầu {loai} #{id} bị từ chối", $"Yêu cầu {loai} #{id} không được chấp nhận. Lý do: {r.LyDoTuChoi}"),
            _ => (null, null)
        };
        if (kq.Item2 is { Length: > 1000 }) kq.Item2 = kq.Item2[..997] + "...";
        return kq;
    }
}

public class WarrantyUpdateStatusDto
{
    public string TrangThai { get; set; } = null!;
    public string? LyDoTuChoi { get; set; }
    public string? GhiChuXuLy { get; set; }
}

public class WarrantySubmitDto
{
    public int OrderDetailId { get; set; }
    public string LoaiYeuCau { get; set; } = null!;
    public string VanDeGapPhai { get; set; } = null!;
    public string MoTaChiTiet { get; set; } = null!;
    public IFormFileCollection? Images { get; set; }
}
