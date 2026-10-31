namespace Backend.API.Models;
public static class OrderStatus
{
    public const string ChoXacNhan = "ChoXacNhan";
    public const string DaXacNhan = "DaXacNhan";
    public const string DangGiao = "DangGiao";
    public const string DaGiao = "DaGiao";
    public const string DaHuy = "DaHuy";
}
public class Order
{
    public int OrderId { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime NgayDat { get; set; } = DateTime.Now;
    public DateTime? NgayGiaoThanhCong { get; set; }
    public string TrangThai { get; set; } = OrderStatus.ChoXacNhan;
    public decimal TongTien { get; set; }

    // Mã giảm giá áp dụng (server tự tính số tiền giảm, không tin số tiền do trình duyệt gửi lên)
    public int? PromotionId { get; set; }
    public Promotion? Promotion { get; set; }
    public decimal SoTienGiam { get; set; }

    // Thông tin người mua trên hoá đơn GTGT (khách không yêu cầu thì hoá đơn ghi "Bán cho người tiêu dùng")
    public bool XuatHoaDon { get; set; }
    public string? LoaiNguoiMuaHD { get; set; }
    public string? TenNguoiMuaHD { get; set; }
    public string? MaSoThueHD { get; set; }
    public string? DiaChiHD { get; set; }
    // Số định danh cá nhân (chỉ người mua là cá nhân, khi khách tự cung cấp) và email nhận hoá đơn (không bắt buộc)
    public string? SoDinhDanhHD { get; set; }
    public string? EmailHD { get; set; }
    // Cấp khiđơn chuyển sang Đã giao (thời điểm chuyển giao hàng hoá)
    public string? KyHieuHoaDon { get; set; }
    public int? SoHoaDon { get; set; }
    public DateTime? NgayLapHoaDon { get; set; }

    // Địa chỉ giao hàng chuẩn hoá 2 cấp (chỉ nhập tay số nhà + tên đường, còn lại chọn từ danh mục)
    public string SoNhaTenDuongGiao { get; set; } = null!;
    public int TinhId { get; set; }
    public Tinh Tinh { get; set; } = null!;
    public int PhuongXaId { get; set; }
    public PhuongXa PhuongXa { get; set; } = null!;

    public string SDTNhan { get; set; } = null!;

    // Người mua xác nhận thông tin người nhận là chính chủ (tick trước khi đặt hàng)
    public bool XacNhanChinhChu { get; set; } = false;

    public string? GhiChu { get; set; }
    public string PhuongThucThanhToan { get; set; } = "COD";
    public string PhuongThucGiaoHang { get; set; } = "GiaoHangTieuChuan";
    public bool DaThanhToan { get; set; } = false;
    // Chi nhánh xuất hàng cho đơn (khách chọn ở trang chi tiết sản phẩm)
    public int? ChiNhanhId { get; set; }
    public ChiNhanh? ChiNhanh { get; set; }
    public int? NhanVienXuLyId { get; set; }
    public User? NhanVienXuLy { get; set; }
    public ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();

    // Địa chỉ dạng chuỗi tự do của các đơn cũ (trước khi chuẩn hoá Tỉnh -> Xã/Phường)
    public string? DiaChiGiao { get; set; }

    // Đơn cũ không có Xã/Phường hợp lệ thì hiển thị lại địa chỉ dạng chuỗi cũ
    public string DiaChiGiaoDayDu =>
        PhuongXa == null && !string.IsNullOrWhiteSpace(DiaChiGiao)
            ? DiaChiGiao!
            : string.Join(", ", new[] { SoNhaTenDuongGiao, PhuongXa?.TenPhuongXa, Tinh?.TenTinh }
                .Where(x => !string.IsNullOrWhiteSpace(x) && x != "N/A"));
}
