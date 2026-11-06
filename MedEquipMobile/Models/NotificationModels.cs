namespace MedEquipMobile.Models;

// Thông báo trạng thái đơn hàng (api/notifications)
public class NotificationItem
{
    public int NotificationId { get; set; }
    public int? OrderId { get; set; }
    public string TieuDe { get; set; } = string.Empty;
    public string NoiDung { get; set; } = string.Empty;
    public bool DaDoc { get; set; }
    public DateTime NgayTao { get; set; }
    public string NgayText => NgayTao.ToString("HH:mm dd/MM/yyyy");
    public Color NenThe => DaDoc ? Colors.White : Color.FromArgb("#EAF6F4");
}
