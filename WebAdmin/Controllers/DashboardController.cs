using WebAdmin.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
namespace WebAdmin.Controllers;
public class DashboardController : BaseAdminController
{
    private readonly ApiClient _api;
    public DashboardController(ApiClient api) => _api = api;
    public async Task<IActionResult> Index(string timeRange = "week", int? chiNhanhId = null)
    {
        if (timeRange is not ("day" or "week" or "month" or "3m" or "6m" or "9m" or "year" or "all")) timeRange = "week";
        ViewBag.TimeRange = timeRange;
        ViewBag.ChiNhanhId = chiNhanhId;
        // Nhân viên đã gán chi nhánh chỉ nhận về chi nhánh mình (API cũng tự khoá phạm vi)
        ViewBag.ChiNhanh = (await _api.GetAsync<JObject>("api/chinhanh"))?["danhSach"]?.ToObject<List<JObject>>() ?? new List<JObject>();
        var data = await _api.GetAsync<JObject>($"api/dashboard/tong-quan?timeRange={timeRange}&chiNhanhId={chiNhanhId}");
        return View(data);
    }
    
    public async Task<IActionResult> Export(int? chiNhanhId)
    {
        var orders = await _api.GetAsync<JArray>("api/orders");
        if (orders == null) return RedirectToAction("Index");
        if (chiNhanhId.HasValue) orders = new JArray(orders.Where(o => o.Value<int?>("chiNhanhId") == chiNhanhId));
        var csv = new System.Text.StringBuilder();
        csv.AppendLine("Mã Đơn Hàng,Khách Hàng,Tổng Tiền,Trạng Thái,Ngày Đặt,SDT Nhận,Địa Chỉ Giao,Chi Nhánh");
        // Bọc trong dấu nháy để dấu phẩy trong tên/địa chỉ không làm lệch cột
        // Ô bắt đầu bằng = + - @ bị Excel coi là công thức (tên/địa chỉ do khách tự nhập) -> thêm dấu ' để nó chỉ là chữ
        static string O(object? v)
        {
            var s = v?.ToString() ?? "";
            if (s.Length > 0 && "=+-@".Contains(s[0])) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        foreach (var o in orders)
        {
            csv.AppendLine(string.Join(",", O(o["orderId"]), O(o["user"]?["hoTen"]), O(o["tongTien"]), O(o["trangThai"]), O(o["ngayDat"]),
                O(o["sdtNhan"]), O(o["diaChiGiaoDayDu"]), O(o["chiNhanh"]?["tenChiNhanh"])));
        }
        byte[] bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return File(bytes, "text/csv", "BaoCaoDonHang.csv");
    }

    public async Task<IActionResult> Backup()
    {
        // Gọi qua ApiClient để dùng đúng địa chỉ API trong cấu hình (ApiBaseUrl) như mọi trang khác
        var bytes = await _api.GetBytesAsync("api/database/backup");
        if (bytes == null)
        {
            TempData["Loi"] = "Sao lưu dữ liệu thất bại.";
            return RedirectToAction("Index");
        }
        return File(bytes, "application/octet-stream", $"MedEquip_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.bak");
    }
}