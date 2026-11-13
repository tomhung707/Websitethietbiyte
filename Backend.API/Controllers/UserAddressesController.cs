using Backend.API.Data;
using Backend.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Backend.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UserAddressesController : ControllerBase
{
    private readonly AppDbContext _db;

    public UserAddressesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> GetMyAddresses()
    {
        var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(userIdStr, out var userId)) return Unauthorized();

        var addresses = await _db.UserAddresses
            .Include(a => a.Tinh)
            .Include(a => a.PhuongXa)
            .Where(a => a.UserId == userId)
            .Select(a => new
            {
                a.UserAddressId,
                a.SDT,
                a.SoNhaTenDuong,
                a.TinhId,
                a.PhuongXaId,
                TenTinh = a.Tinh.TenTinh,
                TenPhuongXa = a.PhuongXa.TenPhuongXa,
                a.IsDefault
            })
            .ToListAsync();

        return Ok(addresses);
    }

    [HttpPost]
    public async Task<IActionResult> CreateAddress([FromBody] UserAddressDto dto)
    {
        var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(userIdStr, out var userId)) return Unauthorized();

        if (!await _db.PhuongXas.AnyAsync(p => p.PhuongXaId == dto.PhuongXaId && p.TinhId == dto.TinhId))
            return BadRequest(new { message = "Xã/Phường không thuộc Tỉnh/Thành phố đã chọn." });
        var exists = await _db.UserAddresses.AnyAsync(a => a.UserId == userId && a.SDT == dto.SDT && a.SoNhaTenDuong == dto.SoNhaTenDuong);
        if (exists)
        {
            return BadRequest(new { message = "Địa chỉ này đã có trong sổ địa chỉ của bạn." });
        }

        var newAddress = new UserAddress
        {
            UserId = userId,
            SDT = dto.SDT,
            SoNhaTenDuong = dto.SoNhaTenDuong,
            TinhId = dto.TinhId,
            PhuongXaId = dto.PhuongXaId,
            IsDefault = false
        };

        _db.UserAddresses.Add(newAddress);
        await _db.SaveChangesAsync();

        return Ok(new { success = true, message = "Lưu địa chỉ thành công." });
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteAddress(int id)
    {
        var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(userIdStr, out var userId)) return Unauthorized();

        var address = await _db.UserAddresses.FirstOrDefaultAsync(a => a.UserAddressId == id && a.UserId == userId);
        if (address == null) return NotFound();

        _db.UserAddresses.Remove(address);
        await _db.SaveChangesAsync();

        return Ok(new { success = true });
    }
}

public class UserAddressDto
{
    public string SDT { get; set; } = null!;
    public string SoNhaTenDuong { get; set; } = null!;
    public int TinhId { get; set; }
    public int PhuongXaId { get; set; }
}
