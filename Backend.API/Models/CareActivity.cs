namespace Backend.API.Models;

public static class CareTaskType
{
    public const string ChuaDanhGia = "ChuaDanhGia";       // ThamChieuId = OrderId
    public const string SapHetBaoHanh = "SapHetBaoHanh";   // ThamChieuId = OrderDetailId
    public const string MuaLaiVatTu = "MuaLaiVatTu";       // ThamChieuId = OrderDetailId của lần mua gần nhất
    public const string SapRoiBo = "SapRoiBo";             // ThamChieuId = UserId

    public static readonly string[] TatCa = { ChuaDanhGia, SapHetBaoHanh, MuaLaiVatTu, SapRoiBo };
}

public static class CareResult
{
    public const string DaLienHe = "DaLienHe";
    public const string DaGuiEmail = "DaGuiEmail";
    public const string BoQua = "BoQua";

    public static readonly string[] TatCa = { DaLienHe, DaGuiEmail, BoQua };
}

// Nhật ký chăm sóc: nhân viên đã xử lý một việc "Cần chăm sóc" -> việc đó không hiện lại
public class CareActivity
{
    public int CareId { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public string LoaiViec { get; set; } = null!;
    public int ThamChieuId { get; set; }
    public string KetQua { get; set; } = CareResult.DaLienHe;
    public string? GhiChu { get; set; }

    public int NhanVienId { get; set; }
    public User NhanVien { get; set; } = null!;

    public DateTime NgayThucHien { get; set; } = DateTime.Now;
}
