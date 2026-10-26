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
}
