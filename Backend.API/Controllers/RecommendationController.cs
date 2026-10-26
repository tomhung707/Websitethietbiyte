using System.Security.Claims;
using Backend.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Backend.API.Controllers;
[ApiController]
[Route("api/[controller]")]
public class RecommendationController : ControllerBase
{
    private readonly RecommendationService _service;
    public RecommendationController(RecommendationService service) => _service = service;

    // Gợi ý cá nhân cho khách đang đăng nhập. boQua = sản phẩm đang xem (không gợi ý lại chính nó)
    [HttpGet("top-k")]
    [Authorize]
    public async Task<IActionResult> TopK([FromQuery] int k = 10, [FromQuery] int? boQua = null)
    {
        var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var result = await _service.GetTopKForUserAsync(userId, k, boQua);
        await _service.GhiNhatKyAsync(userId, result.Select(p => p.ProductId));
        return Ok(result);
    }
}
