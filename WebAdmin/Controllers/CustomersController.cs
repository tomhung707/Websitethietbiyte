using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using WebAdmin.Services;
namespace WebAdmin.Controllers;

// Chăm sóc khách hàng: danh sách khách theo nhóm (VIP, Thân thiết, Mới, Sắp rời bỏ, Cần chú ý...)
public class CustomersController : BaseAdminController
{
    private readonly ApiClient _api;
    public CustomersController(ApiClient api) => _api = api;

    public async Task<IActionResult> Index(string? nhom, string? tuKhoa)
    {
        var url = "api/customers?nhom=" + Uri.EscapeDataString(nhom ?? "") + "&tuKhoa=" + Uri.EscapeDataString(tuKhoa ?? "");
        var data = await _api.GetAsync<JObject>(url);
        if (data == null)
        {
            TempData["Loi"] = "Bạn không có quyền xem danh sách khách hàng hoặc không kết nối được API.";
            return RedirectToAction("Index", "Dashboard");
        }
        ViewBag.Nhom = nhom;
        ViewBag.TuKhoa = tuKhoa;
        return View(data);
    }

    // Việc cần chăm sóc sau mua: chưa đánh giá, sắp hết bảo hành, gợi ý mua lại vật tư, khách sắp rời bỏ
    public async Task<IActionResult> Care(string? loai)
    {
        var data = await _api.GetAsync<JObject>("api/customers/care?loai=" + Uri.EscapeDataString(loai ?? ""));
        if (data == null)
        {
            TempData["Loi"] = "Bạn không có quyền xem mục này hoặc không kết nối được API.";
            return RedirectToAction("Index", "Dashboard");
        }
        ViewBag.Loai = loai;
        return View(data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GhiNhanChamSoc(string loai, int thamChieuId, string ketQua, string? ghiChu, string? locLoai)
    {
        var (ok, loi, data) = await _api.PostAsync<JObject>("api/customers/care", new { Loai = loai, ThamChieuId = thamChieuId, KetQua = ketQua, GhiChu = ghiChu });
        if (ok) TempData["Thanhcong"] = data?.Value<string>("message") ?? "Đã ghi nhận.";
        else TempData["Loi"] = ApiClient.DocLoi(loi);
        return RedirectToAction(nameof(Care), new { loai = locLoai });
    }
}
