using Backend.API.Data;
using Backend.API.DTOs;
using Backend.API.Models;
using Backend.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Backend.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TokenService _tokenService;
    private readonly IMemoryCache _cache;
    private readonly EmailService _emailService;
    private readonly OtpService _otp;
    private const string OtpDangKy = "DangKy", OtpDatLaiMatKhau = "DatLaiMK";

    public AuthController(AppDbContext db, TokenService tokenService, IMemoryCache cache, EmailService emailService, OtpService otp)
    {
        _db = db;
        _tokenService = tokenService;
        _cache = cache;
        _emailService = emailService;
        _otp = otp;
    }
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req)
    {
        // Chống dò mật khẩu: sai 5 lần thì khoá đăng nhập email đó 15 phút. Đếm theo email chứ không theo IP
        // vì WebAdmin/WebClient gọi API từ máy chủ nên mọi khách chung một IP.
        var khoaDem = "login-sai:" + req.Email.Trim().ToLowerInvariant();
        var soLanSai = _cache.GetOrCreate(khoaDem, e => { e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15); return new int[1]; })!;
        if (Volatile.Read(ref soLanSai[0]) >= 5)
            return StatusCode(429, new { message = "Đăng nhập sai quá 5 lần. Vui lòng thử lại sau 15 phút hoặc dùng Quên mật khẩu." });
        var user = await _db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == req.Email);
        if (user == null || !user.TrangThai || !BCrypt.Net.BCrypt.Verify(req.MatKhau, user.PasswordHash))
        {
            Interlocked.Increment(ref soLanSai[0]);
            return Unauthorized(new { message = "Email hoặc mật khẩu không đúng" });
        }
        _cache.Remove(khoaDem);
        var token = _tokenService.CreateToken(user, user.Role.RoleName);
        return Ok(new AuthResponse
        {
            Token = token,
            UserId = user.UserId,
            HoTen = user.HoTen,
            Email = user.Email,
            RoleName = user.Role.RoleName
        });
    }
    public class SendOtpRequest { public string Email { get; set; } = null!; }

    [HttpPost("send-otp")]
    public async Task<IActionResult> SendOtp(SendOtpRequest req, [FromServices] IHostEnvironment env)
    {
        if (string.IsNullOrWhiteSpace(req.Email) || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(req.Email))
            return BadRequest(new { message = "Email không hợp lệ" });
        if (await _db.Users.AnyAsync(u => u.Email == req.Email))
            return BadRequest(new { message = "Email đã được sử dụng" });
        if (_otp.ConPhaiCho(OtpDangKy, req.Email) is int cho)
            return BadRequest(new { message = $"Vui lòng chờ {cho} giây trước khi gửi lại mã." });

        var otp = _otp.TaoMa(OtpDangKy, req.Email, TimeSpan.FromMinutes(5));
        
        var sendSuccess = await _emailService.SendEmailAsync(req.Email, "Mã OTP đăng ký tài khoản MedEquip", $"<h2>Mã OTP của bạn là: <b>{otp}</b></h2><p>Mã có hiệu lực trong 5 phút.</p>");
        
        if (!sendSuccess)
        {
            Console.WriteLine($"[DEMO MODE] MÃ OTP CỦA {req.Email} LÀ: {otp}");
            // Chỉ khi chạy thử (Development) mới trả mã về màn hình; chạy thật mà trả thì ai cũng đăng ký được bằng email của người khác
            if (!env.IsDevelopment()) return BadRequest(new { message = "Hiện không gửi được email xác nhận. Vui lòng thử lại sau." });
            return BadRequest(new { message = $"Không thể gửi email thực tế do chưa cấu hình SMTP. (Tính năng Demo) Mã OTP của bạn là: {otp}" });
        }
        
        return Ok(new { message = "Đã gửi mã OTP" });
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest req)
    {
        if (await _db.Users.AnyAsync(u => u.Email == req.Email))
            return BadRequest(new { message = "Email đã được sử dụng" });

        // Mỗi mã chỉ dùng một lần, sai quá 5 lần thì phải gửi mã mới
        if (!_otp.XacNhan(OtpDangKy, req.Email, req.Otp))
            return BadRequest(new { message = "Mã OTP không đúng hoặc đã hết hạn (sai quá 5 lần cần gửi lại mã mới)" });
        if (req.TinhId.HasValue && req.PhuongXaId.HasValue
            && !await _db.PhuongXas.AnyAsync(p => p.PhuongXaId == req.PhuongXaId && p.TinhId == req.TinhId))
            return BadRequest(new { message = "Xã/Phường không thuộc Tỉnh/Thành phố đã chọn" });
        var khachHangRole = await _db.Roles.FirstAsync(r => r.RoleName == "KhachHang");
        var user = new User
        {
            HoTen = req.HoTen,
            Email = req.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.MatKhau),
            SDT = req.SDT,
            DiaChi = req.DiaChi,
            TinhId = req.TinhId,
            PhuongXaId = req.PhuongXaId,
            SoNhaTenDuong = req.SoNhaTenDuong,
            RoleId = khachHangRole.RoleId,
            TrangThai = true
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        var token = _tokenService.CreateToken(user, khachHangRole.RoleName);
        return Ok(new AuthResponse
        {
            Token = token,
            UserId = user.UserId,
            HoTen = user.HoTen,
            Email = user.Email,
            RoleName = khachHangRole.RoleName
        });
    }
    // Bước 1: gửi mã xác nhận về email. Mật khẩu CHƯA đổi cho tới khi nhập đúng mã (bước 2).
    // Luôn trả cùng một thông báo để không lộ email nào có tài khoản.
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest req)
    {
        const string thongBao = "Nếu email có tài khoản, mã xác nhận (hiệu lực 10 phút) đã được gửi tới email đó. "
            + "Khi chưa cấu hình email, mã được in ở cửa sổ console của Backend.API (chế độ demo).";
        if (string.IsNullOrWhiteSpace(req.Email)) return BadRequest(new { message = "Vui lòng nhập email." });
        if (_otp.ConPhaiCho(OtpDatLaiMatKhau, req.Email) is int cho)
            return BadRequest(new { message = $"Vui lòng chờ {cho} giây trước khi gửi lại mã." });

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == req.Email && u.TrangThai);
        if (user == null) return Ok(new { message = thongBao });

        var ma = _otp.TaoMa(OtpDatLaiMatKhau, user.Email, TimeSpan.FromMinutes(10));
        var daGui = await _emailService.SendEmailAsync(user.Email, "Mã đặt lại mật khẩu MedEquip",
            $"<h2>Mã đặt lại mật khẩu của bạn: <b>{ma}</b></h2><p>Mã có hiệu lực 10 phút. Nếu bạn không yêu cầu, hãy bỏ qua email này, mật khẩu hiện tại vẫn giữ nguyên.</p>");
        // Không bao giờ trả mã về response: ai biết email cũng có thể đọc được và chiếm tài khoản
        if (!daGui) Console.WriteLine($"[DEMO MODE] MÃ ĐẶT LẠI MẬT KHẨU CỦA {user.Email}: {ma}");
        return Ok(new { message = thongBao });
    }

    // Bước 2: nhập mã + mật khẩu mới
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest req)
    {
        if (!_otp.XacNhan(OtpDatLaiMatKhau, req.Email, req.Otp))
            return BadRequest(new { message = "Mã xác nhận không đúng hoặc đã hết hạn (sai quá 5 lần cần gửi lại mã mới)." });
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == req.Email && u.TrangThai);
        if (user == null) return BadRequest(new { message = "Tài khoản không tồn tại hoặc đã bị khoá." });
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.MatKhauMoi);
        await _db.SaveChangesAsync();
        return Ok(new { message = "Đặt lại mật khẩu thành công. Bạn có thể đăng nhập bằng mật khẩu mới." });
    }
    [HttpGet("profile")]
    [Authorize]
    public async Task<IActionResult> GetProfile()
    {
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == userId);
        if (user == null) return NotFound();
        return Ok(new
        {
            user.UserId,
            user.HoTen,
            user.Email,
            user.SDT,
            user.DiaChi,
            user.SoNhaTenDuong,
            user.TinhId,
            user.PhuongXaId,
            RoleName = user.Role.RoleName
        });
    }
    public class UpdateProfileRequest
    {
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Email là bắt buộc"), System.ComponentModel.DataAnnotations.EmailAddress(ErrorMessage = "Email không hợp lệ"), System.ComponentModel.DataAnnotations.MaxLength(100)]
        public string Email { get; set; } = null!;
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Họ tên là bắt buộc"), System.ComponentModel.DataAnnotations.StringLength(100, MinimumLength = 3, ErrorMessage = "Họ tên từ 3-100 ký tự")]
        public string HoTen { get; set; } = null!;
        [System.ComponentModel.DataAnnotations.RegularExpression(@"^(0(3[2-9]|5[5689]|7[06789]|8[1-9]|9[0-46-9]))[0-9]{7}$", ErrorMessage = "Số điện thoại không đúng định dạng số di động Việt Nam")]
        public string? SDT { get; set; }
        public int? TinhId { get; set; }
        public int? PhuongXaId { get; set; }
        public string? SoNhaTenDuong { get; set; }
    }
    [HttpPut("profile")]
    [Authorize]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest req)
    {
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return NotFound();
        if (req.Email != user.Email && await _db.Users.AnyAsync(u => u.Email == req.Email))
        {
            return BadRequest(new { message = "Email này đã được sử dụng bởi tài khoản khác." });
        }
        if (req.PhuongXaId.HasValue && !await _db.PhuongXas.AnyAsync(p => p.PhuongXaId == req.PhuongXaId && p.TinhId == req.TinhId))
            return BadRequest(new { message = "Xã/Phường không thuộc Tỉnh/Thành phố đã chọn." });
        user.Email = req.Email;
        user.HoTen = req.HoTen;
        user.SDT = req.SDT;
        user.TinhId = req.TinhId;
        user.PhuongXaId = req.PhuongXaId;
        user.SoNhaTenDuong = req.SoNhaTenDuong;
        
        await _db.SaveChangesAsync();
        return Ok(new { success = true });
    }

    public class ChangePasswordRequest
    {
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Vui lòng nhập mật khẩu cũ")]
        public string OldPassword { get; set; } = null!;
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Vui lòng nhập mật khẩu mới"), System.ComponentModel.DataAnnotations.MinLength(6, ErrorMessage = "Mật khẩu mới tối thiểu 6 ký tự"), System.ComponentModel.DataAnnotations.MaxLength(100)]
        public string NewPassword { get; set; } = null!;
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req)
    {
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return NotFound();
        if (!BCrypt.Net.BCrypt.Verify(req.OldPassword, user.PasswordHash))
            return BadRequest(new { message = "Mật khẩu cũ không chính xác." });
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword);
        await _db.SaveChangesAsync();
        return Ok(new { success = true });
    }
}