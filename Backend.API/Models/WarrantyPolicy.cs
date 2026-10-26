namespace Backend.API.Models;

// Quy định bảo hành / đổi trả dùng chung cho API khách hàng và trang quản trị
public static class WarrantyPolicy
{
    // Được đổi trả trong vòng 15 ngày kể từ ngày nhận hàng
    public const int SoNgayDoiTra = 15;

    // Những trạng thái coi là yêu cầu còn đang mở (chưa kết thúc) -> không cho gửi trùng
    public static readonly string[] TrangThaiDangMo =
    {
        WarrantyRequestStatus.ChoDuyet,
        WarrantyRequestStatus.DangXuLy,
        WarrantyRequestStatus.DaDuyet
    };

    public static readonly string[] DuoiAnhHopLe = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
    public static readonly string[] DuoiVideoHopLe = { ".mp4", ".webm", ".mov", ".avi" };
    public const long DungLuongToiDaMoiFile = 15 * 1024 * 1024;
    public const int SoFileToiDa = 10;

    // Đơn giao trước khi có cột NgayGiaoThanhCong sẽ bị null -> tạm lấy ngày đặt làm mốc
    public static DateTime? NgayNhanHang(Order order) =>
        order.TrangThai == OrderStatus.DaGiao ? order.NgayGiaoThanhCong ?? order.NgayDat : null;

    public static WarrantyTimeline TinhThoiHan(DateTime ngayNhan, int baoHanhThang, DateTime now)
    {
        var hanDoiTra = ngayNhan.AddDays(SoNgayDoiTra);
        DateTime? hanBaoHanh = baoHanhThang > 0 ? ngayNhan.AddMonths(baoHanhThang) : null;
        return new WarrantyTimeline
        {
            NgayNhanHang = ngayNhan,
            SoNgayDaSuDung = Math.Max(0, (now.Date - ngayNhan.Date).Days),
            BaoHanhThang = baoHanhThang,
            HanDoiTra = hanDoiTra,
            ConHanDoiTra = hanDoiTra >= now,
            SoNgayConDoiTra = Math.Max(0, (hanDoiTra.Date - now.Date).Days),
            HanBaoHanh = hanBaoHanh,
            ConHanBaoHanh = hanBaoHanh.HasValue && hanBaoHanh.Value >= now,
            SoNgayConBaoHanh = hanBaoHanh.HasValue ? Math.Max(0, (hanBaoHanh.Value.Date - now.Date).Days) : 0
        };
    }
}

public class WarrantyTimeline
{
    public DateTime NgayNhanHang { get; set; }
    public int SoNgayDaSuDung { get; set; }
    public int BaoHanhThang { get; set; }
    public DateTime HanDoiTra { get; set; }
    public bool ConHanDoiTra { get; set; }
    public int SoNgayConDoiTra { get; set; }
    public DateTime? HanBaoHanh { get; set; }
    public bool ConHanBaoHanh { get; set; }
    public int SoNgayConBaoHanh { get; set; }
}
