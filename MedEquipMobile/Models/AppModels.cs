using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MedEquipMobile.Models;

public class AuthResponse
{
    public string Token { get; set; }
    public int UserId { get; set; }
    public string HoTen { get; set; }
    public string Email { get; set; }
    public string RoleName { get; set; }
}

public class UserProfileDto
{
    public int UserId { get; set; }
    public string HoTen { get; set; }
    public string Email { get; set; }
    public string SDT { get; set; }
    public string DiaChi { get; set; }
    public string SoNhaTenDuong { get; set; }
    public string RoleName { get; set; }
}

public class LoginRequest
{
    public string Email { get; set; }
    public string MatKhau { get; set; }
}

public class RegisterRequest
{
    public string HoTen { get; set; }
    public string Email { get; set; }
    public string MatKhau { get; set; }
    public string SDT { get; set; }
    public string DiaChi { get; set; }
    public int TinhId { get; set; } = 1;
    public int PhuongXaId { get; set; } = 4;
    public string SoNhaTenDuong { get; set; } = "Địa chỉ mặc định";
    public string Otp { get; set; } = "";
}

public class Category : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private bool _isSelected;
    // Đang được chọn làm bộ lọc ở trang chủ (để tô màu chip)
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public int CategoryId { get; set; }
    public string TenDanhMuc { get; set; }
    public string Name => TenDanhMuc;
    public string? MoTa { get; set; }
    public string? Description => MoTa;
    public string? IconUrl { get; set; }
}

public class ProductListResponse
{
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<Product> Items { get; set; } = new();
}

public static class TextHelpers
{
    public static string CleanHtmlText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var decoded = System.Net.WebUtility.HtmlDecode(input);
        var text = System.Text.RegularExpressions.Regex.Replace(decoded, @"</?(p|h1|h2|h3|h4|div|li|br)[^>]*>", "\n", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        text = System.Text.RegularExpressions.Regex.Replace(text, @"<[^>]+>", string.Empty);
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\n\s*\n", "\n\n");
        return text.Trim();
    }
}

public class Product
{
    public int ProductId { get; set; }
    public string TenSP { get; set; } = string.Empty;
    public string Name => string.IsNullOrEmpty(TenSP) ? "Sản phẩm Y tế" : TenSP;
    // Tên cho thẻ sản phẩm (tối đa ~2 dòng): tự cắt kèm "…" vì TailTruncation + MaxLines
    // trên Android trong lưới hay chỉ hiện dòng đầu
    public string ShortName
    {
        get
        {
            if (Name.Length <= 40) return Name;
            var cat = Name.LastIndexOf(' ', 39);
            return Name[..(cat > 20 ? cat : 39)].TrimEnd(' ', '-', ',') + "…";
        }
    }
    public string? MoTa { get; set; }
    public string Description 
    {
        get
        {
            var cleaned = TextHelpers.CleanHtmlText(MoTa);
            return string.IsNullOrWhiteSpace(cleaned) ? "Chưa có mô tả sản phẩm." : cleaned;
        }
    }
    public string RawHtmlDescription
    {
        get
        {
            if (string.IsNullOrWhiteSpace(MoTa)) return "<p>Chưa có mô tả sản phẩm.</p>";
            return System.Net.WebUtility.HtmlDecode(MoTa);
        }
    }
    public decimal Gia { get; set; }
    public decimal Price => Gia;
    public decimal? KhuyenMai { get; set; }
    public string? HinhAnh { get; set; }
    
    public string MainImageUrl 
    {
        get
        {
            if (string.IsNullOrWhiteSpace(HinhAnh)) return "no_image.png";
            if (HinhAnh.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || HinhAnh.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) 
                return HinhAnh;
                
            var baseUrl = Constants.BaseUrl.TrimEnd('/');
            var imagePath = HinhAnh.StartsWith('/') ? HinhAnh : $"/{HinhAnh}";
            return $"{baseUrl}{imagePath}";
        }
    }
    
    public string? TenDanhMuc { get; set; }
    public string CategoryName => string.IsNullOrEmpty(TenDanhMuc) ? "Thiết bị Y tế" : TenDanhMuc;
    public double DiemDanhGiaTB { get; set; }
    public double AverageRating => DiemDanhGiaTB;
    
    public decimal FinalPrice => KhuyenMai.HasValue && KhuyenMai.Value > 0 
        ? Gia - (Gia * KhuyenMai.Value / 100m) 
        : Gia;
}

public class ProductDetail : Product
{
    public string? ThongSoKyThuat { get; set; }
    public string? HuongDanSuDung { get; set; }
    public string CleanThongSoKyThuat => TextHelpers.CleanHtmlText(ThongSoKyThuat);
    public string CleanHuongDanSuDung => TextHelpers.CleanHtmlText(HuongDanSuDung);
    public List<string> Images { get; set; } = new();
    public List<Review> Reviews { get; set; } = new();
    public List<ProductImage> ProductImages { get; set; } = new();
    public int BaoHanhThang { get; set; }

    // Ảnh chính + ảnh phụ (giống thư viện ảnh trên web); đường dẫn tương đối nối với API
    public List<string> GalleryUrls
    {
        get
        {
            var ds = new List<string> { MainImageUrl };
            foreach (var img in ProductImages)
            {
                if (string.IsNullOrWhiteSpace(img.Url)) continue;
                ds.Add(img.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? img.Url
                    : $"{Constants.BaseUrl.TrimEnd('/')}/{img.Url.TrimStart('/')}");
            }
            return ds.Distinct().ToList();
        }
    }

    public string RatingText => Reviews.Count > 0
        ? $"{Reviews.Average(r => r.SoSao):0.0} / 5 ({Reviews.Count} đánh giá)"
        : "Chưa có đánh giá";
    public string RatingStars => Reviews.Count > 0
        ? new string('★', (int)Math.Round(Reviews.Average(r => r.SoSao))).PadRight(5, '☆')
        : "☆☆☆☆☆";
    public string WarrantyText => BaoHanhThang > 0 ? $"BH {BaoHanhThang} tháng" : "Đổi trả 15 ngày";
}

public class ProductImage
{
    public int ImageId { get; set; }
    public string Url { get; set; } = string.Empty;
}

public class Review
{
    public int ReviewId { get; set; }
    public int SoSao { get; set; }
    public int Rating => SoSao;
    public string BinhLuan { get; set; }
    public string Comment => BinhLuan;
    public DateTime NgayTao { get; set; }
    public DateTime CreatedAt => NgayTao;
    public string TenNguoiDung { get; set; }
    public string CustomerName => TenNguoiDung;
}

public class CartItem
{
    public Product Product { get; set; }
    public int Quantity { get; set; }
    public decimal Total => Product.FinalPrice * Quantity;

    // Ưu đãi hiện tại áp cho dòng này (CartViewModel gán lại mỗi lần tính giỏ), 0 = không giảm
    public int PhanTramGiam { get; set; }
    public bool CoGiam => PhanTramGiam > 0;
    public bool KhongGiam => !CoGiam;
    public decimal DonGiaSauGiam => Math.Round(Product.FinalPrice * (100 - PhanTramGiam) / 100m, 0);
    public string NhanGiam => $"-{PhanTramGiam}%";
}

// Ưu đãi còn hiệu lực (api/promotions/hieu-luc); SanPham rỗng = áp dụng cho mọi sản phẩm
public class KhuyenMaiHieuLuc
{
    public int PromotionId { get; set; }
    public string TenKM { get; set; } = string.Empty;
    public int PhanTramGiam { get; set; }
    public List<int> SanPham { get; set; } = new();
    public bool ApDungCho(int productId) => SanPham.Count == 0 || SanPham.Contains(productId);
}

public class Order
{
    public int OrderId { get; set; }
    public DateTime NgayDat { get; set; }
    public DateTime OrderDate => NgayDat;
    public decimal TongTien { get; set; }
    public decimal TotalAmount => TongTien;
    public string TrangThai { get; set; } = "ChoXacNhan";
    // Trạng thái hiển thị cho khách, giữ TrangThai là mã gốc từ API
    public string Status => TrangThai switch
    {
        "ChoXacNhan" => "Chờ xác nhận",
        "DaXacNhan" => "Đã xác nhận",
        "DangGiao" => "Đang giao",
        "DaGiao" => "Đã giao",
        "DaHuy" => "Đã huỷ",
        _ => TrangThai
    };
    public string PhuongThucThanhToan { get; set; } = "COD";
    public string PaymentMethod => PhuongThucThanhToan;
    public string SoNhaTenDuongGiao { get; set; }
    public string DiaChiGiaoHang => SoNhaTenDuongGiao ?? "Địa chỉ giao hàng";
    public string SDTNhan { get; set; }
    public string SoDienThoai => SDTNhan ?? "0912345678";
    
    public List<OrderDetail> OrderDetails { get; set; } = new();
}

public class OrderDetail
{
    public int ProductId { get; set; }
    public string ProductName { get; set; }
    public string MainImageUrl { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class Tinh
{
    public int TinhId { get; set; }
    public string TenTinh { get; set; } = string.Empty;
    public override string ToString() => TenTinh;
}

public class PhuongXa
{
    public int PhuongXaId { get; set; }
    public string TenPhuongXa { get; set; } = string.Empty;
    public override string ToString() => TenPhuongXa;
}

public class OrderCreateDto
{
    public string SoNhaTenDuongGiao { get; set; } = "123 Nguyễn Văn Cừ";
    public int TinhId { get; set; } = 1;
    public int PhuongXaId { get; set; } = 4;
    public string SDTNhan { get; set; } = "0912345678";
    public bool XacNhanChinhChu { get; set; } = true;
    public string PhuongThucThanhToan { get; set; } = "COD";
    public string PhuongThucGiaoHang { get; set; } = "GiaoHangTieuChuan";
    public string GhiChu { get; set; } = "Đặt hàng từ ứng dụng Mobile";
    public int? PromotionId { get; set; }
    public List<OrderItemDto> ChiTiet { get; set; } = new();
}

public class OrderItemDto
{
    public int ProductId { get; set; }
    public int SoLuong { get; set; }
}
