using WebAdmin.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
namespace WebAdmin.Controllers;
public class OrdersController : BaseAdminController
{
    private readonly ApiClient _api;
    public OrdersController(ApiClient api) => _api = api;
    public async Task<IActionResult> Index(string? trangThai, string? tuKhoa, int? chiNhanhId)
    {
        var all = await _api.GetAsync<List<JObject>>("api/orders");
        if (all == null)
        {
            ViewBag.Loi = "Không tải được danh sách đơn hàng. Kiểm tra Backend.API đã chạy và tài khoản có quyền xem đơn hàng.";
            all = new List<JObject>();
        }
        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            var k = tuKhoa.Trim().TrimStart('#');
            all = all.Where(o => o.Value<string>("orderId") == k
                || (o["user"]?.Value<string>("hoTen") ?? "").Contains(k, StringComparison.OrdinalIgnoreCase)
                || (o.Value<string>("sdtNhan") ?? "").Contains(k)).ToList();
        }
        // Nhân viên đã gán chi nhánh: API đã lọc sẵn; Admin lọc thêm theo chi nhánh ở đây
        ViewBag.ChiNhanh = (await _api.GetAsync<JObject>("api/chinhanh"))?["danhSach"]?.ToObject<List<JObject>>() ?? new List<JObject>();
        ViewBag.ChiNhanhId = chiNhanhId;
        if (chiNhanhId.HasValue) all = all.Where(o => o.Value<int?>("chiNhanhId") == chiNhanhId).ToList();
        ViewBag.DemTheoTrangThai = all.GroupBy(o => o.Value<string>("trangThai") ?? "").ToDictionary(g => g.Key, g => g.Count());
        ViewBag.TrangThai = trangThai;
        ViewBag.TuKhoa = tuKhoa;
        var list = string.IsNullOrEmpty(trangThai) ? all : all.Where(o => o.Value<string>("trangThai") == trangThai).ToList();
        return View(list);
    }
    public async Task<IActionResult> Detail(int id)
    {
        var order = await _api.GetAsync<JObject>($"api/orders/{id}");
        if (order == null) return NotFound();
        return View(order);
    }
    public async Task<IActionResult> HoaDon(int id)
    {
        var hd = await _api.GetAsync<JObject>($"api/orders/{id}/hoa-don");
        if (hd == null) { TempData["Loi"] = "Đơn hàng chưa có hoá đơn (hoá đơn được lập khi đơn đã giao)."; return RedirectToAction("Detail", new { id }); }
        return View(hd);
    }
    public class CapNhatTrangThaiVM{ public string TrangThai { get; set; } = null!; }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CapNhatTrangThai(int id, string trangThai)
    {
        var (ok, loi) = await _api.PutAsync($"api/orders/{id}/trangthai", new CapNhatTrangThaiVM { TrangThai = trangThai });
        if (ok) TempData["Thanhcong"] = "Đã cập nhật trạng thái đơn hàng";
        else TempData["Loi"] = "Cập nhật trạng thái thất bại: " + ApiClient.DocLoi(loi);
        return RedirectToAction("Detail", new { id });
    }
}
