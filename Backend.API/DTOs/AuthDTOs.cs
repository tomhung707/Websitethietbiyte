using System.ComponentModel.DataAnnotations;
namespace Backend.API.DTOs;
public class LoginRequest
{
    [Required(ErrorMessage = "Vui lòng nhập Email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = null!;
    
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    public string MatKhau { get; set; } = null!;
}
public class RegisterRequest
{
    [Required(ErrorMessage = "Họ tên là bắt buộc")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Họ tên từ 3-100 ký tự")]
    public string HoTen { get; set; } = null!;
    
    [Required(ErrorMessage = "Email là bắt buộc")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = null!;
    
    [Required(ErrorMessage = "Mật khẩu là bắt buộc")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu phải từ 8 đến 100 ký tự")]
    // Ít nhất 1 chữ hoa (kể cả chữ hoa có dấu), 1 chữ số, 1 ký tự đặc biệt; không chứa khoảng trắng
    [RegularExpression(@"^(?=.*\p{Lu})(?=.*\d)(?=.*[^\p{L}\p{N}\s])\S+$",
        ErrorMessage = "Mật khẩu phải có ít nhất 1 chữ hoa, 1 chữ số, 1 ký tự đặc biệt và không chứa khoảng trắng")]
    public string MatKhau { get; set; } = null!;
    
    [RegularExpression(@"^(0(3[2-9]|5[5689]|7[06789]|8[1-9]|9[0-46-9]))[0-9]{7}$",
        ErrorMessage = "Số điện thoại không đúng định dạng số di động Việt Nam (VD: 0912345678)")]
    public string? SDT { get; set; }
    public string? DiaChi { get; set; }
    
    public int? TinhId { get; set; }
    public int? PhuongXaId { get; set; }
    public string? SoNhaTenDuong { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã OTP")]
    public string Otp { get; set; } = null!;
}
public class AuthResponse
{
    public string Token { get; set; } = null!;
    public int UserId { get; set; }
    public string HoTen { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string RoleName { get; set; } = null!;
}
public class ForgotPasswordRequest
{
    public string Email { get; set; } = null!;
}
public class ResetPasswordRequest
{
    [Required(ErrorMessage = "Vui lòng nhập email"), EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = null!;

    [Required(ErrorMessage = "Vui lòng nhập mã xác nhận")]
    public string Otp { get; set; } = null!;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
    [MinLength(6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
    [MaxLength(100, ErrorMessage = "Mật khẩu tối đa 100 ký tự")]
    public string MatKhauMoi { get; set; } = null!;
}