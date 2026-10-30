using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using WebAdmin.Services;
namespace WebAdmin.Controllers;
public class UsersController : BaseAdminController
{
    private readonly ApiClient _api;
    public UsersController(ApiClient api) => _api = api;
    public async Task<IActionResult> Index()
    {
        var users = await _api.GetAsync<JArray>("api/users");
        ViewBag.ChiNhanh = (await _api.GetAsync<JObject>("api/chinhanh"))?["danhSach"]?.ToObject<List<JObject>>() ?? new List<JObject>();
        return View(users);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GanChiNhanh(int id, int? chiNhanhId)
    {
        var (ok, loi) = await _api.PutAsync($"api/users/{id}/chi-nhanh", new { ChiNhanhId = chiNhanhId });
        if (ok) TempData["Thanhcong"] = "Đã cập nhật chi nhánh làm việc của nhân viên.";
        else TempData["Loi"] = "Không gán được chi nhánh: " + ApiClient.DocLoi(loi);
        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var result = await _api.PutAsync($"api/users/{id}/toggle-status", new { });
        if (result.ThanhCong)
            TempData["Thanhcong"] = "Cập nhật trạng thái thành công.";
        else
            TempData["Loi"] = "Bạn không có quyền hoặc có lỗi xảy ra.";
        return RedirectToAction(nameof(Index));
    }
    
    public async Task<IActionResult> Details(int id)
    {
        var result = await _api.GetAsync<JObject>($"api/users/{id}/details");
        if (result == null)
        {
            TempData["Loi"] = "Bạn không có quyền xem thông tin tài khoản này.";
            return RedirectToAction(nameof(Index));
        }
        // Ghi chú nội bộ: null nghĩa là tài khoản hiện tại không có quyền CSKH (vd. nhân viên kho)
        ViewBag.GhiChu = await _api.GetAsync<JArray>($"api/customers/{id}/notes");
        return View(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ThemGhiChu(int id, string? noiDung)
    {
        var (ok, loi, _) = await _api.PostAsync<JObject>($"api/customers/{id}/notes", new { NoiDung = noiDung });
        if (ok) TempData["Thanhcong"] = "Đã thêm ghi chú.";
        else TempData["Loi"] = "Không thêm được ghi chú: " + ApiClient.DocLoi(loi);
        return Redirect(Url.Action(nameof(Details), new { id }) + "#ghi-chu");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> XoaGhiChu(int id, int noteId)
    {
        var (ok, loi) = await _api.DeleteAsync($"api/customers/{id}/notes/{noteId}");
        if (ok) TempData["Thanhcong"] = "Đã xoá ghi chú.";
        else TempData["Loi"] = "Không xoá được ghi chú: " + ApiClient.DocLoi(loi);
        return Redirect(Url.Action(nameof(Details), new { id }) + "#ghi-chu");
    }
}
