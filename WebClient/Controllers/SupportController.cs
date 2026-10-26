using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using WebClient.Services;

namespace WebClient.Controllers;

// Hỗ trợ khách hàng: khách gửi phiếu hỗ trợ và trao đổi với nhân viên CSKH
public class SupportController : Controller
{
    private readonly ApiClient _api;
    public SupportController(ApiClient api) => _api = api;

    private IActionResult? YeuCauDangNhap(string returnUrl) =>
        HttpContext.Session.GetString("Token") == null
            ? RedirectToAction("Login", "Account", new { returnUrl })
            : null;

    public async Task<IActionResult> Index()
    {
        if (YeuCauDangNhap("/Support") is { } r) return r;
        var ds = await _api.GetAsync<List<JObject>>("api/support/tickets");
        return View(ds ?? new List<JObject>());
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? orderId)
    {
        if (YeuCauDangNhap("/Support/Create" + (orderId.HasValue ? $"?orderId={orderId}" : "")) is { } r) return r;
        await NapDonHangAsync();
        ViewBag.OrderId = orderId;
        ViewBag.LoaiVanDe = orderId.HasValue ? "DonHang" : null;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string? chuDe, string? loaiVanDe, int? orderId, string? noiDung)
    {
        if (YeuCauDangNhap("/Support/Create") is { } r) return r;
        var (ok, loi, data) = await _api.PostAsync<JObject>("api/support/tickets", new { ChuDe = chuDe, LoaiVanDe = loaiVanDe, OrderId = orderId, NoiDung = noiDung });
        if (ok && data != null)
        {
            TempData["ToastMessage"] = "Đã gửi yêu cầu hỗ trợ. Chúng tôi sẽ phản hồi sớm nhất!";
            return RedirectToAction(nameof(Detail), new { id = data.Value<int>("ticketId") });
        }
        ViewBag.Loi = ApiClient.DocLoi(loi);
        ViewBag.OrderId = orderId;
        ViewBag.LoaiVanDe = loaiVanDe;
        ViewBag.ChuDe = chuDe;
        ViewBag.NoiDung = noiDung;
        await NapDonHangAsync();
        return View();
    }

    private async Task NapDonHangAsync()
    {
        var don = await _api.GetAsync<List<JObject>>("api/orders");
        ViewBag.DonHang = don ?? new List<JObject>();
    }

    public async Task<IActionResult> Detail(int id)
    {
        if (YeuCauDangNhap($"/Support/Detail/{id}") is { } r) return r;
        var data = await _api.GetAsync<JObject>($"api/support/tickets/{id}");
        if (data == null) return NotFound();
        return View(data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int id, string? noiDung)
    {
        if (YeuCauDangNhap($"/Support/Detail/{id}") is { } r) return r;
        var (ok, loi, _) = await _api.PostAsync<JObject>($"api/support/tickets/{id}/messages", new { NoiDung = noiDung });
        if (!ok) TempData["Loi"] = ApiClient.DocLoi(loi);
        return Redirect(Url.Action(nameof(Detail), new { id }) + "#cuoi");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id)
    {
        if (YeuCauDangNhap($"/Support/Detail/{id}") is { } r) return r;
        var (ok, loi, _) = await _api.PostAsync<JObject>($"api/support/tickets/{id}/close", new { });
        if (ok) TempData["ToastMessage"] = "Đã đóng yêu cầu hỗ trợ. Cảm ơn bạn!";
        else TempData["Loi"] = ApiClient.DocLoi(loi);
        return RedirectToAction(nameof(Detail), new { id });
    }
}
