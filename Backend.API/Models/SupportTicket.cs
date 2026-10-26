namespace Backend.API.Models;

public static class TicketStatus
{
    public const string Moi = "Moi";
    public const string DangXuLy = "DangXuLy";
    public const string ChoKhachPhanHoi = "ChoKhachPhanHoi";
    public const string DaGiaiQuyet = "DaGiaiQuyet";
    public const string DaDong = "DaDong";

    public static readonly string[] TatCa = { Moi, DangXuLy, ChoKhachPhanHoi, DaGiaiQuyet, DaDong };
    // Phiếu còn cần nhân viên quan tâm
    public static readonly string[] DangMo = { Moi, DangXuLy, ChoKhachPhanHoi };
}

public static class TicketPriority
{
    public const string Thap = "Thap";
    public const string TrungBinh = "TrungBinh";
    public const string Cao = "Cao";
    public const string KhanCap = "KhanCap";

    public static readonly string[] TatCa = { Thap, TrungBinh, Cao, KhanCap };
}

public static class TicketCategory
{
    public const string DonHang = "DonHang";
    public const string SanPham = "SanPham";
    public const string GiaoHang = "GiaoHang";
    public const string ThanhToan = "ThanhToan";
    public const string TaiKhoan = "TaiKhoan";
    public const string Khac = "Khac";

    public static readonly string[] TatCa = { DonHang, SanPham, GiaoHang, ThanhToan, TaiKhoan, Khac };
}

// Phiếu hỗ trợ khách hàng (CSKH)
public class SupportTicket
{
    public int TicketId { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    // Đơn hàng liên quan (không bắt buộc)
    public int? OrderId { get; set; }
    public Order? Order { get; set; }

    public string ChuDe { get; set; } = null!;
    public string LoaiVanDe { get; set; } = TicketCategory.Khac;
    public string MucDoUuTien { get; set; } = TicketPriority.TrungBinh;
    public string TrangThai { get; set; } = TicketStatus.Moi;

    public int? NhanVienPhuTrachId { get; set; }
    public User? NhanVienPhuTrach { get; set; }

    public DateTime NgayTao { get; set; } = DateTime.Now;
    public DateTime NgayCapNhat { get; set; } = DateTime.Now;

    public ICollection<SupportMessage> Messages { get; set; } = new List<SupportMessage>();
}

public class SupportMessage
{
    public int MessageId { get; set; }

    public int TicketId { get; set; }
    public SupportTicket Ticket { get; set; } = null!;

    public int NguoiGuiId { get; set; }
    public User NguoiGui { get; set; } = null!;

    // true = nhân viên trả lời, false = khách hàng
    public bool LaNhanVien { get; set; }
    public string NoiDung { get; set; } = null!;
    public DateTime NgayTao { get; set; } = DateTime.Now;
}
