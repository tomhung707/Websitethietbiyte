using WebClient.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
namespace WebClient.Controllers;
// Khung chat trợ lý AI: trình duyệt gửi lịch sử hội thoại về đây, WebClient chuyển tiếp sang Backend.API (api/chat)
public class ChatController : Controller
{
    private readonly ApiClient _api;
    public ChatController(ApiClient api) => _api = api;

    public class TinNhanVM
    {
        public string Role { get; set; } = "";
        public string Content { get; set; } = "";
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send([FromBody] List<TinNhanVM> messages)
    {
        var (thanhCong, loi, kq) = await _api.PostAsync<JObject>("api/chat", new { messages });
        return thanhCong
            ? Json(new { ok = true, reply = kq?.Value<string>("reply") })
            : Json(new { ok = false, message = ApiClient.DocLoi(loi) });
    }
}
