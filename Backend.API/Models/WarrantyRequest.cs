namespace Backend.API.Models;

public static class WarrantyRequestStatus
{
    public const string ChoDuyet = "ChoDuyet";
    public const string DangXuLy = "DangXuLy";
    public const string DaDuyet = "DaDuyet";
    public const string TuChoi = "TuChoi";
    public const string HoanThanh = "HoanThanh";
}

public static class WarrantyRequestType
{
    public const string DoiTra = "DoiTra";
    public const string BaoHanh = "BaoHanh";
}

public class WarrantyRequest
{
    public int RequestId { get; set; }
    
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    
    public int OrderDetailId { get; set; }
    public OrderDetail OrderDetail { get; set; } = null!;
    
    public string LoaiYeuCau { get; set; } = WarrantyRequestType.BaoHanh;
    
    // Ví dụ: Lỗi kỹ thuật, Bể vỡ do vận chuyển, Giao sai hàng
    public string VanDeGapPhai { get; set; } = null!;
    
    public string MoTaChiTiet { get; set; } = null!;
    
    public string TrangThai { get; set; } = WarrantyRequestStatus.ChoDuyet;
    
    // Ghi chú của admin khi từ chối hoặc xử lý
    public string? LyDoTuChoi { get; set; }

    // Ghi chú xử lý admin gửi cho khách (VD: đã nhận hàng, đã đổi sản phẩm mới, đã hoàn tiền)
    public string? GhiChuXuLy { get; set; }
    
    public DateTime NgayTao { get; set; } = DateTime.Now;
    public DateTime? NgayCapNhat { get; set; }
    
    public ICollection<WarrantyMedia> WarrantyMedias { get; set; } = new List<WarrantyMedia>();
}
