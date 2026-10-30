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

    public static string TrangThaiChiNhanh(string? ma) => ma switch
    {
        "HoatDong" => "Hoạt động",
        "TamNgung" => "Tạm ngưng",
        "ChuaSanSang" => "Chưa nhập kho",
        _ => ma ?? ""
    };

    public static string MauTrangThaiChiNhanh(string? ma) => ma switch
    {
        "HoatDong" => "bg-success",
        "TamNgung" => "bg-secondary",
        _ => "bg-warning text-dark"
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

    public static string NhomKhach(string? ma) => ma switch
    {
        "VIP" => "VIP",
        "ThanThiet" => "Thân thiết",
        "Moi" => "Khách mới",
        "KhachThuong" => "Khách thường",
        "SapRoiBo" => "Sắp rời bỏ",
        "CanChuY" => "Cần chú ý",
        _ => ma ?? ""
    };

    // Lớp màu (dash-chip c-*) + icon cho từng nhóm khách
    public static (string Mau, string Icon) KieuNhomKhach(string? ma) => ma switch
    {
        "VIP" => ("c-yellow", "bi-gem"),
        "ThanThiet" => ("c-violet", "bi-heart-fill"),
        "Moi" => ("c-aqua", "bi-stars"),
        "KhachThuong" => ("c-blue", "bi-person"),
        "SapRoiBo" => ("c-orange", "bi-hourglass-bottom"),
        "CanChuY" => ("c-red", "bi-exclamation-octagon"),
        _ => ("c-gray", "bi-person")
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
