namespace Backend.API.Models;
// Thông báo gửi tới tài khoản khách (hiện ở chuông thông báo trên web và app, đồng thời gửi email)
public class Notification
{
    public int NotificationId { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    // Đơn hàng liên quan (để bấm vào thông báo mở đúng đơn), null với thông báo chung
    public int? OrderId { get; set; }
    public string TieuDe { get; set; } = null!;
    public string NoiDung { get; set; } = null!;
    public bool DaDoc { get; set; }
    public DateTime NgayTao { get; set; } = DateTime.Now;
}
