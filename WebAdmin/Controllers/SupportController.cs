using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using WebAdmin.Services;
namespace WebAdmin.Controllers;

// Hỗ trợ khách hàng: nhân viên CSKH xem, nhận, trả lời và xử lý phiếu hỗ trợ
public class SupportController : BaseAdminController
{
    private readonly ApiClient _api;
    public SupportController(ApiClient api) => _api = api;

    public async Task<IActionResult> Index(string? trangThai = "DangMo", string? uuTien = null, bool cuaToi = false, string? tuKhoa = null)
    {
        var url = "api/support/admin/tickets?trangThai=" + Uri.EscapeDataString(trangThai ?? "")
                + "&uuTien=" + Uri.EscapeDataString(uuTien ?? "")
                + "&cuaToi=" + (cuaToi ? "true" : "false")
                + "&tuKhoa=" + Uri.EscapeDataString(tuKhoa ?? "");
        var data = await _api.GetAsync<JObject>(url);
        if (data == null)
        {
            TempData["Loi"] = "Bạn không có quyền xem phiếu hỗ trợ hoặc không kết nối được API.";
            return RedirectToAction("Index", "Dashboard");
        }
        ViewBag.TrangThai = trangThai;
        ViewBag.UuTien = uuTien;
        ViewBag.CuaToi = cuaToi;
        ViewBag.TuKhoa = tuKhoa;
        return View(data);
    }

    public async Task<IActionResult> Detail(int id)
    {
        var data = await _api.GetAsync<JObject>($"api/support/tickets/{id}");
        if (data == null) return NotFound();
        ViewBag.NhanVien = await _api.GetAsync<JArray>("api/support/admin/staff") ?? new JArray();
        ViewBag.ToiLa = HttpContext.Session.GetString("HoTen");
        return View(data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int id, string? noiDung, string? trangThaiSauKhiGui)
    {
        var (ok, loi, _) = await _api.PostAsync<JObject>($"api/support/tickets/{id}/messages", new { NoiDung = noiDung, TrangThaiSauKhiGui = trangThaiSauKhiGui });
        if (ok) TempData["Thanhcong"] = "Đã gửi trả lời cho khách.";
        else TempData["Loi"] = "Không gửi được: " + ApiClient.DocLoi(loi);
        return Redirect(Url.Action(nameof(Detail), new { id }) + "#cuoi");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Nhan(int id)
    {
        var (ok, loi, _) = await _api.PostAsync<JObject>($"api/support/admin/tickets/{id}/nhan", new { });
        if (ok) TempData["Thanhcong"] = "Bạn đã nhận xử lý phiếu này.";
        else TempData["Loi"] = ApiClient.DocLoi(loi);
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CapNhat(int id, string? trangThai, string? mucDoUuTien, int? nhanVienPhuTrachId)
    {
        var (ok, loi) = await _api.PutAsync($"api/support/admin/tickets/{id}", new
        {
            TrangThai = string.IsNullOrEmpty(trangThai) ? null : trangThai,
            MucDoUuTien = string.IsNullOrEmpty(mucDoUuTien) ? null : mucDoUuTien,
            NhanVienPhuTrachId = nhanVienPhuTrachId
        });
        if (ok) TempData["Thanhcong"] = "Đã cập nhật phiếu hỗ trợ.";
        else TempData["Loi"] = "Cập nhật thất bại: " + ApiClient.DocLoi(loi);
        return RedirectToAction(nameof(Detail), new { id });
    }
}
