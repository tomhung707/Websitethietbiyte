using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using WebClient.Services;
using System.Net.Http.Headers;

namespace WebClient.Controllers;

public class WarrantyController : Controller
{
    private readonly ApiClient _api;

    public WarrantyController(ApiClient api)
    {
        _api = api;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login", "Account", new { returnUrl = "/Warranty/Index" });

        var eligibleProducts = await _api.GetAsync<List<JObject>>("api/warranty/eligible-products");
        return View(eligibleProducts ?? new List<JObject>());
    }

    [HttpGet]
    public async Task<IActionResult> Create(int id) // id là OrderDetailId
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login", "Account", new { returnUrl = $"/Warranty/Create/{id}" });

        // Có thể gọi api lấy chi tiết đơn hàng để verify lại id
        ViewBag.OrderDetailId = id;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Create(int OrderDetailId, string LoaiYeuCau, string VanDeGapPhai, string MoTaChiTiet, IFormFileCollection Images)
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login", "Account");

        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(OrderDetailId.ToString()), "OrderDetailId");
        content.Add(new StringContent(LoaiYeuCau), "LoaiYeuCau");
        content.Add(new StringContent(VanDeGapPhai), "VanDeGapPhai");
        content.Add(new StringContent(MoTaChiTiet), "MoTaChiTiet");

        if (Images != null)
        {
            foreach (var img in Images)
            {
                var streamContent = new StreamContent(img.OpenReadStream());
                streamContent.Headers.ContentType = new MediaTypeHeaderValue(img.ContentType);
                content.Add(streamContent, "Images", img.FileName);
            }
        }

        var (thanhCong, loi, _) = await _api.PostMultipartAsync<JObject>("api/warranty/requests", content);

        if (thanhCong)
        {
            TempData["ToastMessage"] = "Gửi yêu cầu bảo hành/đổi trả thành công! Chúng tôi sẽ xử lý sớm nhất.";
            return RedirectToAction("History");
        }
        else
        {
            ViewBag.Loi = loi ?? "Có lỗi xảy ra, vui lòng thử lại sau.";
            ViewBag.OrderDetailId = OrderDetailId;
            return View();
        }
    }

    [HttpGet]
    public async Task<IActionResult> History()
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login", "Account", new { returnUrl = "/Warranty/History" });

        var requests = await _api.GetAsync<List<JObject>>("api/warranty/requests");
        return View(requests ?? new List<JObject>());
    }
}
