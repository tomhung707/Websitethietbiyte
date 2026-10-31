namespace WebClient.Helpers;

// Đổi mã trạng thái lưu trong DB (ChoXacNhan, DangGiao...) sang chữ tiếng Việt + màu badge để hiển thị
public static class HienThi
{
    // Nội dung từ trình soạn thảo đã là HTML -> giữ nguyên; văn bản thuần -> đổi xuống dòng thành <br/>
    public static string NoiDungHtml(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return System.Text.RegularExpressions.Regex.IsMatch(s, @"<(p|ul|ol|li|br|div|h\d|table|strong|b)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            ? s
            : s.Replace("\n", "<br/>");
    }

    public static string TrangThaiDon(string? ma) => ma switch
    {
        "ChoXacNhan" => "Chờ xác nhận",
        "DaXacNhan" => "Đã xác nhận",
        "DangGiao" => "Đang giao",
        "DaGiao" => "Đã giao",
        "DaHuy" => "Đã hủy",
        _ => ma ?? ""
    };

    public static string MauTrangThaiDon(string? ma) => ma switch
    {
        "ChoXacNhan" => "bg-warning text-dark",
        "DaXacNhan" => "bg-info text-dark",
        "DangGiao" => "bg-primary",
        "DaGiao" => "bg-success",
        "DaHuy" => "bg-danger",
        _ => "bg-secondary"
    };

    public static string TrangThaiYeuCau(string? ma) => ma switch
    {
        "ChoDuyet" => "Chờ duyệt",
        "DangXuLy" => "Đang xử lý",
        "DaDuyet" => "Đã duyệt",
        "TuChoi" => "Từ chối",
        "HoanThanh" => "Hoàn thành",
        _ => ma ?? ""
    };

    public static string PhuongThucThanhToan(string? ma) => ma switch
    {
        "COD" => "Thanh toán khi nhận hàng (COD)",
        "Transfer" => "Chuyển khoản",
        _ => ma ?? ""
    };

    public static string PhuongThucGiaoHang(string? ma) => ma switch
    {
        "GiaoHangTieuChuan" => "Giao hàng tiêu chuẩn",
        "GiaoHangHoaToc" => "Giao hàng hỏa tốc",
        _ => ma ?? ""
    };

    // ===== Phiếu hỗ trợ (CSKH) =====
    public static string TrangThaiPhieu(string? ma) => ma switch
    {
        "Moi" => "Mới",
        "DangXuLy" => "Đang xử lý",
        "ChoKhachPhanHoi" => "Chờ khách phản hồi",
        "DaGiaiQuyet" => "Đã giải quyết",
        "DaDong" => "Đã đóng",
        _ => ma ?? ""
    };

    public static string MauTrangThaiPhieu(string? ma) => ma switch
    {
        "Moi" => "bg-warning text-dark",
        "DangXuLy" => "bg-info text-dark",
        "ChoKhachPhanHoi" => "bg-primary",
        "DaGiaiQuyet" => "bg-success",
        "DaDong" => "bg-secondary",
        _ => "bg-secondary"
    };

    public static string LoaiVanDe(string? ma) => ma switch
    {
        "DonHang" => "Đơn hàng",
        "SanPham" => "Sản phẩm",
        "GiaoHang" => "Giao hàng",
        "ThanhToan" => "Thanh toán",
        "TaiKhoan" => "Tài khoản",
        "Khac" => "Khác",
        _ => ma ?? ""
    };

    public static string UuTien(string? ma) => ma switch
    {
        "Thap" => "Thấp",
        "TrungBinh" => "Trung bình",
        "Cao" => "Cao",
        "KhanCap" => "Khẩn cấp",
        _ => ma ?? ""
    };
}
