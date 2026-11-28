using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using WebClient.Services;
namespace WebClient.Controllers;

// Thông báo trạng thái đơn hàng của khách (chuông trên thanh menu)
public class ThongBaoController : Controller
{
    private readonly ApiClient _api;
    public ThongBaoController(ApiClient api) => _api = api;
    private bool DaDangNhap => HttpContext.Session.GetString("Token") != null;

    public async Task<IActionResult> Index()
    {
        if (!DaDangNhap) return RedirectToAction("Login", "Account", new { returnUrl = Url.Action("Index") });
        var ds = await _api.GetAsync<List<JObject>>("api/notifications?limit=100") ?? new List<JObject>();
        return View(ds);
    }

    // Trình duyệt gọi định kỳ để cập nhật số trên chuông và bật thông báo khi có tin mới
    [HttpGet]
    public async Task<IActionResult> MoiNhat()
    {
        if (!DaDangNhap) return Json(new { soChuaDoc = 0, ds = Array.Empty<object>() });
        var dem = await _api.GetAsync<JObject>("api/notifications/unread-count");
        var ds = await _api.GetAsync<List<JObject>>("api/notifications?limit=5") ?? new List<JObject>();
        return Content(new JObject
        {
            ["soChuaDoc"] = dem?.Value<int>("soChuaDoc") ?? 0,
            ["ds"] = new JArray(ds)
        }.ToString(), "application/json");
    }

    // Bấm vào một thông báo: đánh dấu đã đọc rồi mở đơn hàng liên quan
    public async Task<IActionResult> Mo(int id, int? orderId, int? yeuCauId)
    {
        if (!DaDangNhap) return RedirectToAction("Login", "Account");
        await _api.PutAsync($"api/notifications/{id}/read", new { });
        // Thông báo bảo hành / đổi trả: mở trang lịch sử yêu cầu và cuộn tới đúng yêu cầu
        if (yeuCauId.HasValue) return Redirect($"/Warranty/History#yc-{yeuCauId.Value}");
        return orderId.HasValue ? RedirectToAction("Detail", "Orders", new { id = orderId }) : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DocHet()
    {
        if (DaDangNhap) await _api.PutAsync("api/notifications/read-all", new { });
        return RedirectToAction(nameof(Index));
    }
}
