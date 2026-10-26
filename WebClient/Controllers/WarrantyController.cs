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
    public async Task<IActionResult> Policy()
    {
        var policy = await _api.GetAsync<JObject>("api/warranty/policy");
        ViewBag.SoNgayDoiTra = policy?.Value<int?>("soNgayDoiTra") ?? 15;
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login", "Account", new { returnUrl = "/Warranty/Index" });

        var products = await _api.GetAsync<List<JObject>>("api/warranty/eligible-products");
        return View(products ?? new List<JObject>());
    }

    private async Task<JObject?> LaySanPhamDaMuaAsync(int orderDetailId)
    {
        var products = await _api.GetAsync<List<JObject>>("api/warranty/eligible-products");
        return products?.FirstOrDefault(p => p.Value<int>("orderDetailId") == orderDetailId);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int id) // id là OrderDetailId
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login", "Account", new { returnUrl = $"/Warranty/Create/{id}" });

        var item = await LaySanPhamDaMuaAsync(id);
        if (item == null)
        {
            TempData["ToastMessage"] = "Không tìm thấy sản phẩm đã nhận trong tài khoản của bạn.";
            return RedirectToAction("Index");
        }
        ViewBag.OrderDetailId = id;
        ViewBag.Item = item;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(200 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 200 * 1024 * 1024)]
    public async Task<IActionResult> Create(int OrderDetailId, string LoaiYeuCau, string VanDeGapPhai, string MoTaChiTiet, bool DongYQuyDinh, IFormFileCollection Images)
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login", "Account");

        string? loi = null;
        if (!DongYQuyDinh)
        {
            loi = "Vui lòng xác nhận bạn đã đọc và đồng ý với Quy định Bảo hành & Đổi trả.";
        }
        else
        {
            using var content = new MultipartFormDataContent();
            content.Add(new StringContent(OrderDetailId.ToString()), "OrderDetailId");
            content.Add(new StringContent(LoaiYeuCau ?? ""), "LoaiYeuCau");
            content.Add(new StringContent(VanDeGapPhai ?? ""), "VanDeGapPhai");
            content.Add(new StringContent(MoTaChiTiet ?? ""), "MoTaChiTiet");

            if (Images != null)
            {
                foreach (var img in Images)
                {
                    var streamContent = new StreamContent(img.OpenReadStream());
                    streamContent.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(img.ContentType) ? "application/octet-stream" : img.ContentType);
                    content.Add(streamContent, "Images", img.FileName);
                }
            }

            var (thanhCong, loiApi, _) = await _api.PostMultipartAsync<JObject>("api/warranty/requests", content);
            if (thanhCong)
            {
                TempData["ToastMessage"] = "Gửi yêu cầu bảo hành/đổi trả thành công! Chúng tôi sẽ xử lý sớm nhất.";
                return RedirectToAction("History");
            }
            loi = DocLoi(loiApi);
        }

        ViewBag.Loi = loi;
        ViewBag.OrderDetailId = OrderDetailId;
        ViewBag.Item = await LaySanPhamDaMuaAsync(OrderDetailId);
        return View();
    }

    // API trả lỗi dạng chuỗi JSON ("...") hoặc { message } -> lấy câu thông báo dễ đọc
    private static string DocLoi(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return "Có lỗi xảy ra, vui lòng thử lại sau.";
        try
        {
            var token = JToken.Parse(json);
            if (token.Type == JTokenType.String) return token.ToString();
            return token["message"]?.ToString() ?? "Có lỗi xảy ra, vui lòng thử lại sau.";
        }
        catch (Newtonsoft.Json.JsonException)
        {
            return json;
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
