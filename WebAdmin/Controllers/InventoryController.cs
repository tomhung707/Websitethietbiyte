using WebAdmin.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
namespace WebAdmin.Controllers;
public class InventoryController : BaseAdminController
{
    private readonly ApiClient _api;
    public InventoryController(ApiClient api) => _api = api;
    public async Task<IActionResult> Index(int? chiNhanhId)
    {
        var list = await _api.GetAsync<List<JObject>>($"api/inventory?chiNhanhId={chiNhanhId}");
        // Nhân viên đã gán chi nhánh chỉ nhận về đúng 1 chi nhánh nên không cần ô chọn
        var cn = await _api.GetAsync<JObject>("api/chinhanh");
        ViewBag.ChiNhanh = cn?["danhSach"]?.ToObject<List<JObject>>() ?? new List<JObject>();
        ViewBag.ChiNhanhId = chiNhanhId;
        return View(list ?? new List<JObject>());
    }
    public class CapNhatKhoVM { public int SoLuongTon { get; set; } public int SoLuongToiThieu { get; set; } public int ChiNhanhId { get; set; } public int? SoLuongTonCu { get; set; } }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CapNhat(int productId, int chiNhanhId, int soLuongTon, int soLuongToiThieu, int? soLuongTonCu, int? locChiNhanhId)
    {
        var (ok, loi) = await _api.PutAsync($"api/inventory/{productId}", new CapNhatKhoVM { SoLuongTon = soLuongTon, SoLuongToiThieu = soLuongToiThieu, ChiNhanhId = chiNhanhId, SoLuongTonCu = soLuongTonCu });
        if (ok) TempData["Thanhcong"] = "Đã cập nhật tồn kho";
        else TempData["Loi"] = "Cập nhật tồn kho thất bại: " + ApiClient.DocLoi(loi);
        return RedirectToAction("Index", new { chiNhanhId = locChiNhanhId });
    }
}
