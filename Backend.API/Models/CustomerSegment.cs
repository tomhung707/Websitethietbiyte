namespace Backend.API.Models;

// Phân nhóm khách hàng tự động (CSKH). Mỗi khách có 1 nhóm chính theo giá trị
// + các cờ cảnh báo (có thể đi kèm bất kỳ nhóm nào). Ngưỡng gom ở đây để dễ chỉnh.
public static class CustomerSegment
{
    public const string VIP = "VIP";
    public const string ThanThiet = "ThanThiet";
    public const string Moi = "Moi";
    public const string KhachThuong = "KhachThuong";

    public const string CoSapRoiBo = "SapRoiBo";
    public const string CoCanChuY = "CanChuY";

    public const decimal NguongChiTieuVIP = 20_000_000;
    public const int NguongSoDonVIP = 5;
    public const int NguongSoDonThanThiet = 2;
    public const int SoNgayKhachMoi = 30;
    public const int SoNgayRoiBo = 90;
    public const decimal TyLeHuyCanChuY = 0.3m;
    public const int SoSaoThap = 2;

    public static readonly string[] ThuTuNhom = { VIP, ThanThiet, Moi, KhachThuong };
    public static readonly string[] ThuTuCo = { CoSapRoiBo, CoCanChuY };

    public static (string Nhom, List<string> Co, List<string> LyDo) PhanLoai(CustomerStats s, DateTime now)
    {
        var lyDo = new List<string>();
        string nhom;
        if (s.TongChiTieu >= NguongChiTieuVIP || s.SoDonDaGiao >= NguongSoDonVIP)
        {
            nhom = VIP;
            lyDo.Add(s.TongChiTieu >= NguongChiTieuVIP ? $"Chi tiêu ≥ {NguongChiTieuVIP:N0} đ" : $"≥ {NguongSoDonVIP} đơn đã giao");
        }
        else if (s.SoDonDaGiao >= NguongSoDonThanThiet)
        {
            nhom = ThanThiet;
            lyDo.Add($"{s.SoDonDaGiao} đơn đã giao");
        }
        else if ((now - s.NgayDangKy).TotalDays <= SoNgayKhachMoi || s.SoDonDaGiao == 0)
        {
            nhom = Moi;
            lyDo.Add(s.SoDonDaGiao == 0 ? "Chưa có đơn giao thành công" : $"Đăng ký trong {SoNgayKhachMoi} ngày");
        }
        else
        {
            nhom = KhachThuong;
        }

        var co = new List<string>();
        if (s.LanMuaGanNhat.HasValue && s.SoDonDaGiao > 0 && (now - s.LanMuaGanNhat.Value).TotalDays > SoNgayRoiBo)
        {
            co.Add(CoSapRoiBo);
            lyDo.Add($"{(int)(now - s.LanMuaGanNhat.Value).TotalDays} ngày chưa đặt đơn");
        }
        var tyLeHuy = s.SoDon == 0 ? 0 : (decimal)s.SoDonHuy / s.SoDon;
        if ((s.SoDon >= 2 && tyLeHuy >= TyLeHuyCanChuY) || s.SoDanhGiaThap > 0 || s.SoBaoHanhBiTuChoi > 0)
        {
            co.Add(CoCanChuY);
            if (s.SoDon >= 2 && tyLeHuy >= TyLeHuyCanChuY) lyDo.Add($"Hủy {s.SoDonHuy}/{s.SoDon} đơn");
            if (s.SoDanhGiaThap > 0) lyDo.Add($"{s.SoDanhGiaThap} đánh giá ≤ {SoSaoThap} sao");
            if (s.SoBaoHanhBiTuChoi > 0) lyDo.Add($"{s.SoBaoHanhBiTuChoi} yêu cầu bảo hành bị từ chối");
        }
        return (nhom, co, lyDo);
    }
}

// Số liệu tối thiểu để phân nhóm một khách
public class CustomerStats
{
    public DateTime NgayDangKy { get; set; }
    public decimal TongChiTieu { get; set; }
    public int SoDon { get; set; }
    public int SoDonDaGiao { get; set; }
    public int SoDonHuy { get; set; }
    public DateTime? LanMuaGanNhat { get; set; }
    public int SoDanhGiaThap { get; set; }
    public int SoBaoHanhBiTuChoi { get; set; }
}
