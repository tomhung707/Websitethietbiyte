using Backend.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
namespace Backend.API.Controllers;

// Trợ lý tư vấn AI cho khách (không cần đăng nhập). Không lưu hội thoại; giới hạn số lượt theo IP để tránh lạm dụng chi phí API.
[ApiController]
[Route("api/chat")]
public class ChatController : ControllerBase
{
    private const int SoLuotToiDa = 30;
    private static readonly TimeSpan KhungGio = TimeSpan.FromMinutes(10);

    private readonly ChatService _chat;
    private readonly IMemoryCache _cache;
    private readonly ILogger<ChatController> _logger;
    public ChatController(ChatService chat, IMemoryCache cache, ILogger<ChatController> logger) { _chat = chat; _cache = cache; _logger = logger; }

    public class ChatDto
    {
        public List<ChatService.TinNhan> Messages { get; set; } = new();
    }

    [HttpPost]
    public async Task<IActionResult> Gui(ChatDto dto, CancellationToken ct)
    {
        if (!_chat.DaCauHinh)
            return StatusCode(503, new { message = "Trợ lý AI chưa được bật. Bạn vui lòng gọi hotline 1900 1234 hoặc gửi phiếu hỗ trợ." });
        if (dto.Messages.Count == 0 || dto.Messages[^1].Role != "user" || string.IsNullOrWhiteSpace(dto.Messages[^1].Content))
            return BadRequest(new { message = "Vui lòng nhập câu hỏi." });

        var khoa = $"chat:{HttpContext.Connection.RemoteIpAddress}";
        var dem = _cache.GetOrCreate(khoa, e => { e.AbsoluteExpirationRelativeToNow = KhungGio; return new int[1]; })!;
        if (Interlocked.Increment(ref dem[0]) > SoLuotToiDa)
            return StatusCode(429, new { message = "Bạn đã hỏi khá nhiều trong thời gian ngắn, vui lòng thử lại sau ít phút." });

        try
        {
            return Ok(new { reply = await _chat.TraLoiAsync(dto.Messages, ct) });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "[Chat] Lỗi gọi trợ lý AI");
            return StatusCode(502, new { message = "Trợ lý đang gặp sự cố, bạn thử lại sau hoặc gọi hotline 1900 1234." });
        }
    }
}
