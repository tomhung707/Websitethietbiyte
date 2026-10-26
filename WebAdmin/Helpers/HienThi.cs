namespace WebAdmin.Helpers;

// Đổi mã trạng thái lưu trong DB (ChoXacNhan, DangGiao...) sang chữ tiếng Việt + màu badge để hiển thị
public static class HienThi
{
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

    public static string VaiTro(string? ma) => ma switch
    {
        "Admin" => "Quản trị viên",
        "KhachHang" => "Khách hàng",
        "NhanVienKho" => "Nhân viên kho",
        "NhanVienCSKH" => "Nhân viên CSKH",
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
}
