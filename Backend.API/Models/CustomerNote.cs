namespace Backend.API.Models;

// Ghi chú nội bộ của nhân viên về một khách hàng (khách không nhìn thấy)
public class CustomerNote
{
    public int NoteId { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public int NhanVienId { get; set; }
    public User NhanVien { get; set; } = null!;

    public string NoiDung { get; set; } = null!;
    public DateTime NgayTao { get; set; } = DateTime.Now;
}
