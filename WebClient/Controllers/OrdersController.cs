using WebClient.Models;
using WebClient.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
namespace WebClient.Controllers;
public class OrdersController : Controller
{
    private readonly ApiClient _api;
    public OrdersController(ApiClient api) => _api = api;
    public async Task<IActionResult> Index()
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login", "Account", new { returnUrl = "/Orders" });
        var list = await _api.GetAsync<List<JObject>>("api/orders");
        return View(list ?? new List<JObject>());
    }
    public async Task<IActionResult> Detail(int id)
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login", "Account", new { returnUrl = $"/Orders/Detail/{id}" });
        var order = await _api.GetAsync<JObject>($"api/orders/{id}");
        if (order == null) return NotFound();
        return View(order);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var (thanhCong, loi, _) = await _api.PostAsync<JObject>($"api/orders/{id}/cancel", null);
        if (thanhCong) TempData["ToastMessage"] = "Đã hủy đơn hàng thành công.";
        else TempData["Loi"] = loi ?? "Không thể hủy đơn hàng này.";
        return RedirectToAction("Detail", new { id });
    }
    public async Task<IActionResult> HoaDon(int id)
    {
        var hd = await _api.GetAsync<JObject>($"api/orders/{id}/hoa-don");
        if (hd == null) { TempData["Loi"] = "Đơn hàng chưa có hoá đơn (hoá đơn được lập khi đơn đã giao)."; return RedirectToAction("Detail", new { id }); }
        return View(hd);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReOrder(int id, [FromServices] CartService cartService)
    {
        var order = await _api.GetAsync<JObject>($"api/orders/{id}");
        if (order == null) return NotFound();
        // Mua lại từ đúng chi nhánh của đơn cũ
        var chiNhanhId = order.Value<int?>("chiNhanhId") ?? 1;
        var gio = cartService.LayGioHang();
        if (gio.ChiNhanhId != null && gio.ChiNhanhId != chiNhanhId)
        {
            TempData["Loi"] = $"Giỏ hàng đang lấy hàng tại {gio.TenChiNhanh}, còn đơn #{id} lấy hàng tại chi nhánh khác. Hãy đặt xong hoặc xoá giỏ hàng trước.";
            return RedirectToAction("Index", "Cart");
        }
        foreach(var d in order["orderDetails"]!)
        {
            cartService.ThemVaoGio(new CartItem
            {
                ChiNhanhId = chiNhanhId,
                TenChiNhanh = order["chiNhanh"]?.Value<string>("tenChiNhanh"),
                ProductId = d.Value<int>("productId"),
                TenSP = d["product"]!.Value<string>("tenSP")!,
                Gia = d.Value<decimal>("donGia"),
                HinhAnh = d["product"]!.Value<string>("hinhAnh"),
                SoLuong = d.Value<int>("soLuong")
            });
        }
        TempData["ToastMessage"] = "Đã thêm các sản phẩm trong đơn cũ vào giỏ hàng.";
        return RedirectToAction("Index", "Cart");
    }
}
