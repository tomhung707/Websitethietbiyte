using Backend.API.Data;
using Backend.API.Models;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Services;

// Báo cho khách khi đơn hàng đổi trạng thái: lưu thông báo trong hệ thống (web và app đọc qua API)
// và gửi kèm email. Push qua Firebase cần tài khoản Google Cloud nên chưa dùng; app tự hỏi API định kỳ.
public class ThongBaoService
{
    private readonly AppDbContext _db;
    private readonly EmailService _email;
    private readonly ILogger<ThongBaoService> _logger;
    public ThongBaoService(AppDbContext db, EmailService email, ILogger<ThongBaoService> logger)
    {
        _db = db; _email = email; _logger = logger;
    }

    public static string TenTrangThai(string trangThai) => trangThai switch
    {
        OrderStatus.ChoXacNhan => "Chờ xác nhận",
        OrderStatus.DaXacNhan => "Đã xác nhận",
        OrderStatus.DangGiao => "Đang giao",
        OrderStatus.DaGiao => "Đã giao",
        OrderStatus.DaHuy => "Đã huỷ",
        _ => trangThai
    };

    public static (string TieuDe, string NoiDung) SoanNoiDung(int orderId, string trangThai, bool khachTuHuy = false) => trangThai switch
    {
        OrderStatus.ChoXacNhan => ($"Đặt hàng thành công #{orderId}", $"Đơn hàng #{orderId} đã được ghi nhận và đang chờ cửa hàng xác nhận."),
        OrderStatus.DaXacNhan => ($"Đơn hàng #{orderId} đã được xác nhận", $"Cửa hàng đã xác nhận đơn hàng #{orderId} và đang chuẩn bị hàng."),
        OrderStatus.DangGiao => ($"Đơn hàng #{orderId} đang được giao", $"Đơn hàng #{orderId} đã giao cho đơn vị vận chuyển, vui lòng giữ máy để nhận hàng."),
        OrderStatus.DaGiao => ($"Giao hàng thành công #{orderId}", $"Đơn hàng #{orderId} đã giao thành công. Thời hạn bảo hành, đổi trả được tính từ hôm nay."),
        OrderStatus.DaHuy => ($"Đơn hàng #{orderId} đã huỷ", khachTuHuy
            ? $"Đơn hàng #{orderId} đã được huỷ theo yêu cầu của bạn."
            : $"Đơn hàng #{orderId} đã bị cửa hàng huỷ. Nếu đã chuyển khoản, tiền sẽ được hoàn lại."),
        _ => ($"Cập nhật đơn hàng #{orderId}", $"Đơn hàng #{orderId} chuyển sang trạng thái {TenTrangThai(trangThai)}.")
    };

    // Gọi sau khi đơn đã lưu xong. Lỗi gửi thông báo không được làm hỏng thao tác xử lý đơn.
    public async Task BaoTrangThaiDonAsync(Order order, bool khachTuHuy = false)
    {
        try
        {
            var (tieuDe, noiDung) = SoanNoiDung(order.OrderId, order.TrangThai, khachTuHuy);
            _db.Notifications.Add(new Notification { UserId = order.UserId, OrderId = order.OrderId, TieuDe = tieuDe, NoiDung = noiDung });
            await _db.SaveChangesAsync();

            var email = await _db.Users.Where(u => u.UserId == order.UserId).Select(u => u.Email).FirstOrDefaultAsync();
            if (string.IsNullOrEmpty(email)) return;
            var body = $"<p>{System.Net.WebUtility.HtmlEncode(noiDung)}</p>"
                     + $"<p>Trạng thái hiện tại: <b>{TenTrangThai(order.TrangThai)}</b>. Tổng tiền: {order.TongTien:N0} đ.</p>"
                     + "<p>MedEquip - Thiết bị y tế</p>";
            // Không chờ SMTP (có thể mất vài giây) để nhân viên bấm đổi trạng thái không bị treo
            var guiEmail = _email;
            _ = Task.Run(() => guiEmail.SendEmailAsync(email, $"[MedEquip] {tieuDe}", body));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Không tạo được thông báo cho đơn {OrderId}", order.OrderId);
        }
    }
}
