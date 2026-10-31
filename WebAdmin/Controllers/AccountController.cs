using WebAdmin.Models;
using WebAdmin.Services;
using Microsoft.AspNetCore.Mvc;
namespace WebAdmin.Controllers;
public class AccountController : Controller
{
    private readonly ApiClient _api;
    public AccountController(ApiClient api) => _api = api;
    [HttpGet]
    public IActionResult Login()
    {
        if (!string.IsNullOrEmpty(HttpContext.Session.GetString("Token")))
            return RedirectToAction("Index", "Dashboard");
        return View();
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVM vm)
    {
        var (thanhCong, loi, data) = await _api.PostAsync<AuthResponseVM>("api/auth/login", vm);
        if (!thanhCong || data == null)
        {
            ViewBag.Loi = "Đăng nhập thất bại. Kiểm tra lại email/mật khẩu.";
            return View(vm);
        }
        if (data.RoleName == "KhachHang")
        {
            ViewBag.Loi = "Tài khoản khách hàng không được phép đăng nhập trang quản trị.";
            return View(vm);
        }
        HttpContext.Session.SetString("Token", data.Token);
        HttpContext.Session.SetString("HoTen", data.HoTen);
        HttpContext.Session.SetString("RoleName", data.RoleName);
        HttpContext.Session.SetInt32("UserId", data.UserId);
        return RedirectToAction("Index", "Dashboard");
    }
    public IActionResult Logout()
    {
        HttpContext.Session.Clear();
        return RedirectToAction("Login");
    }
    [HttpGet]
    public IActionResult ForgotPassword()
    {
        return View();
    }
    // Bước 1: gửi mã xác nhận về email (mật khẩu chưa thay đổi)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(string email)
    {
        ViewBag.Email = email;
        if (string.IsNullOrWhiteSpace(email))
        {
            ViewBag.Loi = "Vui lòng nhập email.";
            return View();
        }
        var (thanhCong, loi, data) = await _api.PostAsync<Newtonsoft.Json.Linq.JObject>("api/auth/forgot-password", new { Email = email.Trim() });
        if (!thanhCong) { ViewBag.Loi = ApiClient.DocLoi(loi); return View(); }
        ViewBag.ThongBao = data?.Value<string>("message");
        ViewBag.BuocNhapMa = true;
        return View();
    }
    // Bước 2: nhập mã xác nhận + mật khẩu mới
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string email, string otp, string matKhauMoi, string nhapLai)
    {
        ViewBag.Email = email;
        ViewBag.BuocNhapMa = true;
        if (string.IsNullOrWhiteSpace(matKhauMoi) || matKhauMoi != nhapLai)
        {
            ViewBag.Loi = "Mật khẩu nhập lại không khớp.";
            return View("ForgotPassword");
        }
        var (thanhCong, loi, data) = await _api.PostAsync<Newtonsoft.Json.Linq.JObject>("api/auth/reset-password", new { Email = email, Otp = otp, MatKhauMoi = matKhauMoi });
        if (!thanhCong) { ViewBag.Loi = ApiClient.DocLoi(loi); return View("ForgotPassword"); }
        TempData["Thanhcong"] = data?.Value<string>("message") ?? "Đặt lại mật khẩu thành công.";
        return RedirectToAction("Login");
    }
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login");
        var profile = await _api.GetAsync<Newtonsoft.Json.Linq.JObject>("api/auth/profile");
        if (profile == null) return RedirectToAction("Login");
        return View(profile);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(string email, string hoTen, string? sdt, string? diaChi)
    {
        var (ok, loi) = await _api.PutAsync("api/auth/profile", new { Email = email, HoTen = hoTen, SDT = sdt, DiaChi = diaChi });
        if (ok)
        {
            TempData["Thanhcong"] = "Cập nhật hồ sơ thành công.";
            HttpContext.Session.SetString("HoTen", hoTen);
        }
        else
        {
            TempData["Loi"] = loi ?? "Cập nhật thất bại. Email có thể đã tồn tại.";
        }
        return RedirectToAction("Profile");
    }
}
