using Microsoft.EntityFrameworkCore.ChangeTracking;
namespace Backend.API.Services;

// Hỗ trợ khoá lạc quan (optimistic locking) bằng cột RowVersion.
// Form sửa giữ lại RowVersion lúc mở trang; khi lưu, giá trị đó được đặt làm giá trị gốc để EF sinh
// câu UPDATE ... WHERE Id = @id AND RowVersion = @rowVersionCu. Không khớp dòng nào nghĩa là bản ghi
// đã bị người khác sửa, EF ném DbUpdateConcurrencyException và controller trả về 409 Conflict.
public static class KhoaLacQuan
{
    // Trả về false nếu chuỗi base64 không hợp lệ. Chuỗi rỗng (client cũ không gửi) thì giữ nguyên
    // giá trị vừa đọc từ CSDL, tức là vẫn chặn được xung đột xảy ra giữa lúc đọc và lúc lưu.
    public static bool GanPhienBanGoc<T>(EntityEntry<T> entry, string? rowVersionBase64) where T : class
    {
        if (string.IsNullOrWhiteSpace(rowVersionBase64)) return true;
        byte[] giaTri;
        try { giaTri = Convert.FromBase64String(rowVersionBase64); }
        catch (FormatException) { return false; }
        entry.Property("RowVersion").OriginalValue = giaTri;
        return true;
    }
}
