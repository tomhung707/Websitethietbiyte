using System.Security.Claims;
using Backend.API.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Controllers;

// Thông báo của tài khoản đang đăng nhập (web và app gọi định kỳ để hiện số chưa đọc trên chuông)
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly AppDbContext _db;
    public NotificationsController(AppDbContext db) => _db = db;
    private int CurrentUserId => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

    [HttpGet]
    public async Task<IActionResult> GetMine([FromQuery] int limit = 30)
    {
        limit = Math.Clamp(limit, 1, 100);
        var ds = await _db.Notifications.AsNoTracking()
            .Where(n => n.UserId == CurrentUserId)
            .OrderByDescending(n => n.NgayTao).ThenByDescending(n => n.NotificationId)
            .Take(limit)
            .Select(n => new { n.NotificationId, n.OrderId, n.WarrantyRequestId, n.TieuDe, n.NoiDung, n.DaDoc, n.NgayTao })
            .ToListAsync();
        return Ok(ds);
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount()
        => Ok(new { soChuaDoc = await _db.Notifications.CountAsync(n => n.UserId == CurrentUserId && !n.DaDoc) });

    [HttpPut("{id}/read")]
    public async Task<IActionResult> MarkRead(int id)
    {
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.NotificationId == id && x.UserId == CurrentUserId);
        if (n == null) return NotFound();
        n.DaDoc = true;
        await _db.SaveChangesAsync();
        return Ok(new { success = true });
    }

    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllRead()
    {
        var ds = await _db.Notifications.Where(x => x.UserId == CurrentUserId && !x.DaDoc).ToListAsync();
        foreach (var n in ds) n.DaDoc = true;
        await _db.SaveChangesAsync();
        return Ok(new { success = true, soDaDoc = ds.Count });
    }
}
