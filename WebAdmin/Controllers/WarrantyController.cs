using WebAdmin.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;

namespace WebAdmin.Controllers;

[ChiChoVaiTro("Admin", "NhanVienCSKH")]
public class WarrantyController : BaseAdminController
{
    private readonly ApiClient _api;

    public WarrantyController(ApiClient api) => _api = api;

    public async Task<IActionResult> Index(string? status)
    {
        var url = "api/warranty/admin/requests";
        if (!string.IsNullOrEmpty(status)) url += $"?status={status}";
        
        var list = await _api.GetAsync<List<JObject>>(url);
        ViewBag.CurrentStatus = status;
        return View(list ?? new List<JObject>());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, string trangThai, string? lyDoTuChoi, string? ghiChuXuLy)
    {
        var dto = new { TrangThai = trangThai, LyDoTuChoi = lyDoTuChoi, GhiChuXuLy = ghiChuXuLy ?? "" };
        var res = await _api.PutAsync($"api/warranty/admin/requests/{id}/status", dto);
        
        if (res.ThanhCong)
        {
            TempData["Thanhcong"] = "Đã cập nhật trạng thái yêu cầu bảo hành/đổi trả";
        }
        else
        {
            TempData["Loi"] = "Cập nhật thất bại. Vui lòng kiểm tra lại (Có thể thiếu lý do từ chối).";
        }
        
        return RedirectToAction("Index");
    }
}
