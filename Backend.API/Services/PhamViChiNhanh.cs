using System.Security.Claims;
using Backend.API.Data;
using Backend.API.Models;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Services;

// Phân quyền theo chi nhánh: Admin và nhân viên chưa gán chi nhánh thấy mọi chi nhánh,
// nhân viên đã gán chỉ thấy đơn hàng / tồn kho của chi nhánh mình.
public static class PhamViChiNhanh
{
    // null = không giới hạn chi nhánh. Đọc từ DB (không lấy từ token) để đổi chi nhánh có hiệu lực ngay.
    public static async Task<int?> LayAsync(AppDbContext db, ClaimsPrincipal user)
    {
        if (user.IsInRole("Admin") || user.IsInRole("KhachHang")) return null;
        if (!int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)) return null;
        return await db.Users.Where(u => u.UserId == userId).Select(u => u.ChiNhanhId).FirstOrDefaultAsync();
    }
}
