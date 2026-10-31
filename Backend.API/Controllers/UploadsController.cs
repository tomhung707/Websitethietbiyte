using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Backend.API.Controllers;

// Nơi duy nhất ghi ảnh lên đĩa: luôn lưu vào wwwroot/images/{folder} của Backend.API.
// Trước đây WebAdmin/WebClient tự ghi vào "../Backend.API/wwwroot" theo thư mục đang chạy,
// nên chạy khác thư mục là ảnh bị lưu ra ngoài project (API không thấy, git không có).
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UploadsController : ControllerBase
{
    private static readonly string[] DuoiAnhHopLe = Services.KiemTraFile.DuoiAnh;
    private const long DungLuongToiDa = 10 * 1024 * 1024;
    private readonly IWebHostEnvironment _env;
    public UploadsController(IWebHostEnvironment env) => _env = env;

    [HttpPost("products")]
    [Authorize(Roles = "Admin,NhanVienKho")]
    [RequestSizeLimit(200 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 200 * 1024 * 1024)]
    public Task<IActionResult> UploadProduct([FromForm] List<IFormFile> files) => LuuAnhAsync("products", files);

    [HttpPost("events")]
    [Authorize(Roles = "Admin,NhanVienKho,NhanVienCSKH")]
    public Task<IActionResult> UploadEvent([FromForm] List<IFormFile> files) => LuuAnhAsync("events", files);

    [HttpPost("reviews")]
    public Task<IActionResult> UploadReview([FromForm] List<IFormFile> files) => LuuAnhAsync("reviews", files);

    private async Task<IActionResult> LuuAnhAsync(string folder, List<IFormFile> files)
    {
        files = files.Where(f => f.Length > 0).ToList();
        if (files.Count == 0) return BadRequest(new { message = "Chưa chọn file ảnh." });
        foreach (var file in files)
        {
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!DuoiAnhHopLe.Contains(ext))
                return BadRequest(new { message = $"File \"{Path.GetFileName(file.FileName)}\" không phải định dạng ảnh hợp lệ." });
            if (file.Length > DungLuongToiDa)
                return BadRequest(new { message = $"File \"{Path.GetFileName(file.FileName)}\" vượt quá 10MB." });
            if (!Services.KiemTraFile.LaAnhThat(file))
                return BadRequest(new { message = $"File \"{Path.GetFileName(file.FileName)}\" không phải là ảnh thật (nội dung không khớp định dạng)." });
        }

        var dir = Path.Combine(_env.WebRootPath, "images", folder);
        Directory.CreateDirectory(dir);
        var urls = new List<string>();
        foreach (var file in files)
        {
            var filename = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName).ToLowerInvariant();
            using (var stream = new FileStream(Path.Combine(dir, filename), FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }
            urls.Add($"/images/{folder}/{filename}");
        }
        return Ok(new { urls });
    }
}
