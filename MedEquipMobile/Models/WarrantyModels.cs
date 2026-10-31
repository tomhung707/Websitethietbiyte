namespace MedEquipMobile.Models;

// Một sản phẩm đã nhận, kèm thời hạn đổi trả / bảo hành (api/warranty/eligible-products)
public class WarrantyItem
{
    public int OrderDetailId { get; set; }
    public int OrderId { get; set; }
    public string TenSP { get; set; } = string.Empty;
    public string? HinhAnh { get; set; }
    public int SoLuong { get; set; }
    public DateTime NgayMua { get; set; }
    public DateTime NgayGiao { get; set; }
    public int SoNgayDaSuDung { get; set; }
    public int BaoHanhThang { get; set; }
    public DateTime HanDoiTra { get; set; }
    public int SoNgayConDoiTra { get; set; }
    public DateTime? HanBaoHanh { get; set; }
    public bool CoTheDoiTra { get; set; }
    public bool CoTheBaoHanh { get; set; }
    public int? YeuCauDangMoId { get; set; }

    public string ImageUrl => Constants.AnhDayDu(HinhAnh);
    public string OrderText => $"Đơn #{OrderId} · SL {SoLuong}";
    public string ReceivedText => $"Nhận {NgayGiao:dd/MM/yyyy} · đã dùng {SoNgayDaSuDung} ngày";
    public bool ConHan => CoTheDoiTra || CoTheBaoHanh;
    public bool DangXuLy => YeuCauDangMoId.HasValue;
    public bool CoTheGuiYeuCau => ConHan && !DangXuLy;
    public bool HetHan => !ConHan && !DangXuLy;
    public string DangXuLyText => $"Đang xử lý yêu cầu #{YeuCauDangMoId}";

    // Thanh thời hạn: tỉ lệ thời gian còn lại (0..1), dưới 25% đổi màu cam
    public double DoiTraProgress => CoTheDoiTra
        ? Math.Clamp(SoNgayConDoiTra / Math.Max(1, (HanDoiTra - NgayGiao).TotalDays), 0.04, 1) : 0;
    public string DoiTraText => CoTheDoiTra ? $"còn {SoNgayConDoiTra} ngày" : $"hết hạn {HanDoiTra:dd/MM/yyyy}";
    public Color DoiTraColor => MauThanh(DoiTraProgress);

    public double BaoHanhProgress => CoTheBaoHanh && HanBaoHanh.HasValue
        ? Math.Clamp((HanBaoHanh.Value - DateTime.Now).TotalDays / Math.Max(1, (HanBaoHanh.Value - NgayGiao).TotalDays), 0.04, 1) : 0;
    public string BaoHanhLabel => BaoHanhThang > 0 ? $"Bảo hành {BaoHanhThang} tháng" : "Bảo hành";
    public string BaoHanhText => BaoHanhThang == 0 ? "Không áp dụng"
        : CoTheBaoHanh ? $"đến {HanBaoHanh:dd/MM/yyyy}" : $"hết hạn {HanBaoHanh:dd/MM/yyyy}";
    public Color BaoHanhColor => MauThanh(BaoHanhProgress);

    private static Color MauThanh(double p) =>
        p == 0 ? Color.FromArgb("#8A989B") : p < 0.25 ? Color.FromArgb("#EA580C") : Color.FromArgb("#0E5E6F");
}

// Yêu cầu bảo hành / đổi trả đã gửi (api/warranty/requests)
public class WarrantyRequestItem
{
    public int RequestId { get; set; }
    public int OrderId { get; set; }
    public WarrantyRequestProduct Product { get; set; } = new();
    public string LoaiYeuCau { get; set; } = string.Empty;
    public string VanDeGapPhai { get; set; } = string.Empty;
    public string MoTaChiTiet { get; set; } = string.Empty;
    public string TrangThai { get; set; } = string.Empty;
    public string? LyDoTuChoi { get; set; }
    public DateTime NgayTao { get; set; }

    public string ImageUrl => Constants.AnhDayDu(Product.HinhAnh);
    public string TieuDe => $"#{RequestId} · {(LoaiYeuCau == "DoiTra" ? "Đổi trả" : "Bảo hành")}";
    public string NgayText => $"Gửi {NgayTao:dd/MM/yyyy HH:mm} · Đơn #{OrderId}";
    public bool CoLyDoTuChoi => !string.IsNullOrWhiteSpace(LyDoTuChoi);
    public string TrangThaiText => TrangThai switch
    {
        "ChoDuyet" => "Chờ duyệt",
        "DangXuLy" => "Đang xử lý",
        "DaDuyet" => "Đã duyệt",
        "HoanThanh" => "Hoàn thành",
        "TuChoi" => "Từ chối",
        _ => TrangThai
    };
    public Color TrangThaiNen => TrangThai switch
    {
        "ChoDuyet" => Color.FromArgb("#FFF4DB"),
        "DangXuLy" => Color.FromArgb("#E3F0FA"),
        "DaDuyet" => Color.FromArgb("#E3F4F4"),
        "HoanThanh" => Color.FromArgb("#E3F6EA"),
        "TuChoi" => Color.FromArgb("#FDE8E6"),
        _ => Color.FromArgb("#F1F3F2")
    };
    public Color TrangThaiChu => TrangThai switch
    {
        "ChoDuyet" => Color.FromArgb("#92400E"),
        "DangXuLy" => Color.FromArgb("#1D5D8F"),
        "DaDuyet" => Color.FromArgb("#0E5E6F"),
        "HoanThanh" => Color.FromArgb("#166534"),
        "TuChoi" => Color.FromArgb("#B42318"),
        _ => Color.FromArgb("#5A6A6E")
    };
}

// Chi nhánh công khai (api/chinhanh/cong-khai) cho khối "Ghé cửa hàng" ở trang chủ
public class ChiNhanh
{
    public int ChiNhanhId { get; set; }
    public string TenChiNhanh { get; set; } = string.Empty;
    public string DiaChi { get; set; } = string.Empty;
    public string Sdt { get; set; } = string.Empty;
}

public class WarrantyRequestProduct
{
    public string TenSP { get; set; } = string.Empty;
    public string? HinhAnh { get; set; }
}
