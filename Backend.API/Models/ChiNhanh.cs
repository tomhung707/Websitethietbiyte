namespace Backend.API.Models;
public static class TrangThaiChiNhanh
{
    // Mới tạo, chưa nhập tồn kho bằng Excel lần nào -> khách chưa thấy, chưa nhận đơn
    public const string ChuaSanSang = "ChuaSanSang";
    public const string HoatDong = "HoatDong";
    public const string TamNgung = "TamNgung";
}
public class ChiNhanh
{
    public int ChiNhanhId { get; set; }
    public string TenChiNhanh { get; set; } = null!;
    public string? DiaChi { get; set; }
    public string? SDT { get; set; }
    public string TrangThai { get; set; } = TrangThaiChiNhanh.ChuaSanSang;
    public DateTime NgayTao { get; set; } = DateTime.Now;
}
// Nhật ký mỗi lần nhập tồn kho bằng file Excel
public class LichSuNhapKho
{
    public int LichSuNhapKhoId { get; set; }
    public int ChiNhanhId { get; set; }
    public ChiNhanh ChiNhanh { get; set; } = null!;
    public int NguoiNhapId { get; set; }
    public User NguoiNhap { get; set; } = null!;
    public string TenFile { get; set; } = null!;
    public string CheDo { get; set; } = null!;
    public int SoDongTonKho { get; set; }
    public int SoSanPhamMoi { get; set; }
    public int SoDanhMucMoi { get; set; }
    public DateTime NgayNhap { get; set; } = DateTime.Now;
}
