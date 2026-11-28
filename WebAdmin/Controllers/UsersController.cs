using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using WebAdmin.Services;
namespace WebAdmin.Controllers;
[ChiChoVaiTro("Admin", "NhanVienCSKH")]
public class UsersController : BaseAdminController
{
    private readonly ApiClient _api;
    public UsersController(ApiClient api) => _api = api;
    public async Task<IActionResult> Index()
    {
        var users = await _api.GetAsync<JArray>("api/users");
        ViewBag.ChiNhanh = (await _api.GetAsync<JObject>("api/chinhanh"))?["danhSach"]?.ToObject<List<JObject>>() ?? new List<JObject>();
        return View(users ?? new JArray());
    }
    // ===== Quản trị viên thêm, sửa, xoá tài khoản =====
    private bool LaAdmin => HttpContext.Session.GetString("RoleName") == "Admin";

    private async Task NapChiNhanhAsync()
        => ViewBag.ChiNhanh = (await _api.GetAsync<JObject>("api/chinhanh"))?["danhSach"]?.ToObject<List<JObject>>() ?? new List<JObject>();

    public async Task<IActionResult> Create()
    {
        if (!LaAdmin) { TempData["Loi"] = "Chỉ quản trị viên được thêm tài khoản."; return RedirectToAction(nameof(Index)); }
        await NapChiNhanhAsync();
        return View(new Models.TaiKhoanVM());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Models.TaiKhoanVM vm)
    {
        if (!LaAdmin) return RedirectToAction(nameof(Index));
        if (string.IsNullOrWhiteSpace(vm.MatKhau)) ModelState.AddModelError(nameof(vm.MatKhau), "Mật khẩu là bắt buộc");
        if (!ModelState.IsValid) { await NapChiNhanhAsync(); return View(vm); }
        var (ok, loi, _) = await _api.PostAsync<JObject>("api/users", new
        {
            vm.HoTen, vm.Email, vm.SDT, vm.MatKhau, vm.RoleName,
            ChiNhanhId = vm.RoleName == "KhachHang" ? null : vm.ChiNhanhId
        });
        if (!ok) { ViewBag.Loi = ApiClient.DocLoi(loi); await NapChiNhanhAsync(); return View(vm); }
        TempData["Thanhcong"] = $"Đã tạo tài khoản {vm.Email}.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        if (!LaAdmin) { TempData["Loi"] = "Chỉ quản trị viên được sửa tài khoản."; return RedirectToAction(nameof(Index)); }
        var u = await _api.GetAsync<JObject>($"api/users/{id}");
        if (u == null) return NotFound();
        if (u.Value<string>("roleName") == "Admin") { TempData["Loi"] = "Không sửa tài khoản Admin tại đây."; return RedirectToAction(nameof(Index)); }
        await NapChiNhanhAsync();
        return View(new Models.TaiKhoanVM
        {
            UserId = id,
            HoTen = u.Value<string>("hoTen") ?? "",
            Email = u.Value<string>("email") ?? "",
            SDT = u.Value<string>("sdt"),
            RoleName = u.Value<string>("roleName") ?? "KhachHang",
            ChiNhanhId = u.Value<int?>("chiNhanhId"),
            RowVersion = u.Value<string>("rowVersion")
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Models.TaiKhoanVM vm)
    {
        if (!LaAdmin) return RedirectToAction(nameof(Index));
        ModelState.Remove(nameof(vm.Email));
        ModelState.Remove(nameof(vm.MatKhau));
        if (!string.IsNullOrEmpty(vm.MatKhau) && vm.MatKhau.Length < 6)
            ModelState.AddModelError(nameof(vm.MatKhau), "Mật khẩu mới tối thiểu 6 ký tự");
        if (!ModelState.IsValid) { await NapChiNhanhAsync(); return View(vm); }
        var (ok, loi) = await _api.PutAsync($"api/users/{id}", new
        {
            vm.HoTen, vm.SDT, vm.RoleName,
            ChiNhanhId = vm.RoleName == "KhachHang" ? null : vm.ChiNhanhId,
            MatKhauMoi = string.IsNullOrEmpty(vm.MatKhau) ? null : vm.MatKhau,
            vm.RowVersion
        });
        if (!ok) { ViewBag.Loi = ApiClient.DocLoi(loi); await NapChiNhanhAsync(); return View(vm); }
        TempData["Thanhcong"] = $"Đã cập nhật tài khoản {vm.Email}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (!LaAdmin) return RedirectToAction(nameof(Index));
        var (ok, loi) = await _api.DeleteAsync($"api/users/{id}");
        if (ok) TempData["Thanhcong"] = "Đã xoá tài khoản.";
        else TempData["Loi"] = ApiClient.DocLoi(loi);
        return RedirectToAction(nameof(Index));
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
