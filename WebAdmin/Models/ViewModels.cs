using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace WebAdmin.Models;
public class LoginVM
{
    public string Email { get; set; } = null!;
    public string MatKhau { get; set; } = null!;
}
public class AuthResponseVM
{
    public string Token { get; set; } = null!;
    public int UserId { get; set; }
    public string HoTen { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string RoleName { get; set; } = null!;
}
public class CategoryVM
{
    public int CategoryId { get; set; }
    public string TenDanhMuc { get; set; } = null!;
    public string? MoTa { get; set; }
    public int? DanhMucChaId { get; set; }
    public string? DanhSachDanhMucCon { get; set; }
}
public class SupplierVM
{
    public int SupplierId { get; set; }
    public string TenNCC { get; set; } = null!;
    public string? DiaChi { get; set; }
    public string? SDT { get; set; }
    public string? Email { get; set; }
    public string? NguoiLienHe { get; set; }
}
public class PromotionsVM
{
    public int PromotionId { get; set; }
    public string TenKM { get; set; } = null!;
    public string? MoTa { get; set; }
    public int PhanTramGiam { get; set; }
    public DateTime NgayBatDau { get; set; }
    public DateTime NgayKetThuc { get; set; }
    public bool TrangThai { get; set; } = true;
}

public class ProductVM
{
    public int ProductId { get; set; }

    // Phiên bản bản ghi lúc mở form (khoá lạc quan), API trả 409 nếu người khác đã lưu trước
    public string? RowVersion { get; set; }

    [MaxLength(50, ErrorMessage = "Mã sản phẩm tối đa 50 ký tự")]
    public string? MaSP { get; set; }
    
    [Required(ErrorMessage = "Tên sản phẩm là bắt buộc")]
    [MaxLength(200, ErrorMessage = "Tên sản phẩm quá dài")]
    public string TenSP { get; set; } = null!;
    
    public string? MoTa { get; set; }
    public string? ThongSoKyThuat { get; set; }
    public string? HuongDanSuDung { get; set; }

    [DataType(DataType.Date)]
    public DateTime? HanSuDung { get; set; }

    [Range(0, 240, ErrorMessage = "Thời hạn bảo hành (tháng) không hợp lệ")]
    public int BaoHanhThang { get; set; } = 0;

    [Range(0, double.MaxValue, ErrorMessage = "Giá sản phẩm phải hợp lệ")]
    public decimal Gia { get; set; }
    
    [MaxLength(1000, ErrorMessage = "Đường dẫn hình ảnh quá dài (tối đa 1000 ký tự)")]
    public string? HinhAnh { get; set; }
    
    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public IFormFile? HinhAnhUpload { get; set; }

    // Nhiều ảnh phụ cho sản phẩm (tối đa nhiều tấm)
    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public List<IFormFile>? HinhAnhPhu { get; set; }
    
    // Thêm: Nhiều link ảnh phụ (cách nhau bằng phẩy hoặc xuống dòng)
    public string? HinhAnhPhuLinks { get; set; }
    
    public bool TrangThai { get; set; } = true;

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn danh mục con cho sản phẩm")]
    public int CategoryId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn nhà cung cấp")]
    public int SupplierId { get; set; }
    
    [Range(0, int.MaxValue, ErrorMessage = "Số lượng tồn kho không hợp lệ")]
    public int SoLuongTonBanDau { get; set; }

    // Chi nhánh nhận tồn kho ban đầu khi thêm sản phẩm
    public int? ChiNhanhId { get; set; }
}
// Form quản trị viên thêm / sửa tài khoản
public class TaiKhoanVM
{
    public int UserId { get; set; }
    [Required(ErrorMessage = "Họ tên là bắt buộc")]
    [MaxLength(100, ErrorMessage = "Họ tên tối đa 100 ký tự")]
    public string HoTen { get; set; } = "";
    [Required(ErrorMessage = "Email là bắt buộc")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = "";
    [RegularExpression(@"^0\d{9}$", ErrorMessage = "Số điện thoại gồm 10 chữ số, bắt đầu bằng 0")]
    public string? SDT { get; set; }
    // Khi thêm: bắt buộc. Khi sửa: để trống nếu không đặt lại mật khẩu
    [MinLength(6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
    public string? MatKhau { get; set; }
    public string RoleName { get; set; } = "NhanVienKho";
    public int? ChiNhanhId { get; set; }
    public string? RowVersion { get; set; }
}
