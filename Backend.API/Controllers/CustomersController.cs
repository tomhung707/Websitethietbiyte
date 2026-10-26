using Backend.API.Data;
using Backend.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Backend.API.Controllers;

// Chăm sóc khách hàng (CSKH) - chỉ nhân viên CSKH và Admin
[ApiController]
[Route("api/customers")]
[Authorize(Roles = "Admin,NhanVienCSKH")]
public class CustomersController : ControllerBase
{
    private readonly AppDbContext _db;
    public CustomersController(AppDbContext db) => _db = db;

    private int CurrentUserId => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    private string? CurrentRole => User.FindFirst(ClaimTypes.Role)?.Value;

    [HttpGet("{userId}/notes")]
    public async Task<IActionResult> GetNotes(int userId)
    {
        var notes = await _db.CustomerNotes
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.NgayTao)
            .Select(n => new
            {
                n.NoteId,
                n.NoiDung,
                n.NgayTao,
                n.NhanVienId,
                TenNhanVien = n.NhanVien.HoTen,
                CoTheXoa = n.NhanVienId == CurrentUserId || CurrentRole == "Admin"
            })
            .ToListAsync();
        return Ok(notes);
    }

    [HttpPost("{userId}/notes")]
    public async Task<IActionResult> AddNote(int userId, [FromBody] CustomerNoteDto dto)
    {
        var noiDung = dto.NoiDung?.Trim();
        if (string.IsNullOrEmpty(noiDung)) return BadRequest(new { message = "Nội dung ghi chú không được để trống." });
        if (noiDung.Length > 2000) return BadRequest(new { message = "Ghi chú tối đa 2000 ký tự." });
        if (!await _db.Users.AnyAsync(u => u.UserId == userId)) return NotFound(new { message = "Không tìm thấy khách hàng." });

        var note = new CustomerNote { UserId = userId, NhanVienId = CurrentUserId, NoiDung = noiDung, NgayTao = DateTime.Now };
        _db.CustomerNotes.Add(note);
        await _db.SaveChangesAsync();
        return Ok(new { note.NoteId });
    }

    [HttpDelete("{userId}/notes/{noteId}")]
    public async Task<IActionResult> DeleteNote(int userId, int noteId)
    {
        var note = await _db.CustomerNotes.FirstOrDefaultAsync(n => n.NoteId == noteId && n.UserId == userId);
        if (note == null) return NotFound();
        // Chỉ người viết hoặc Admin được xoá
        if (note.NhanVienId != CurrentUserId && CurrentRole != "Admin")
            return StatusCode(403, new { message = "Bạn chỉ có thể xoá ghi chú do mình viết." });
        _db.CustomerNotes.Remove(note);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

public class CustomerNoteDto
{
    public string? NoiDung { get; set; }
}
