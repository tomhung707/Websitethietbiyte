using WebClient.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
namespace WebClient.Controllers;
public class HomeController : Controller
{
    private readonly ApiClient _api;
    public HomeController(ApiClient api) => _api = api;
    public async Task<IActionResult> Index()
    {
        var sanPhamMoi = await _api.GetAsync<JObject>("api/products/featured?limit=9");
        var danhMuc = await _api.GetAsync<List<JObject>>("api/categories");
        var suKien = await _api.GetAsync<List<JObject>>("api/events/active");
        
        var productsByCategory = new List<dynamic>();
        if (danhMuc != null)
        {
            var tasks = danhMuc.Take(5).Select(async c => 
            {
                var pData = await _api.GetAsync<JObject>($"api/products?categoryId={c["categoryId"]}&pageSize=5");
                return new { Id = c["categoryId"]!.ToString(), Name = c["tenDanhMuc"]!.ToString(), Items = pData?["items"]?.ToObject<List<JObject>>() };
            });
            var results = await Task.WhenAll(tasks);
            foreach (var r in results)
            {
                if (r.Items != null && r.Items.Any())
                {
                    productsByCategory.Add(r);
                }
            }
        }
        ViewBag.ProductsByCategory = productsByCategory;

        List<JObject>? goiY = null;
        if (HttpContext.Session.GetString("Token") != null)
        {
            goiY = await _api.GetAsync<List<JObject>>("api/recommendation/top-k?k=6");
        }
        // Khối "Có sẵn tại chi nhánh": 5 thiết bị nổi bật kèm tồn kho từng chi nhánh
        var nguon = (sanPhamMoi?["items"]?.ToObject<List<JObject>>() ?? new List<JObject>()).Take(5);
        ViewBag.CoSan = (await Task.WhenAll(nguon.Select(p => _api.GetAsync<JObject>($"api/products/{p["productId"]}"))))
            .Where(p => p != null).ToList();
ViewBag.ChiNhanh = await _api.GetAsync<List<JObject>>("api/chinhanh/cong-khai") ?? new List<JObject>();
        ViewBag.DanhMuc = danhMuc ?? new List<JObject>();
        ViewBag.GoiY = goiY;
        ViewBag.Events = suKien ?? new List<JObject>();

        // Mục "Đang giảm giá": sản phẩm thuộc các khuyến mãi còn hiệu lực hôm nay (khách chọn ưu đãi ở bước thanh toán)
        var homNay = DateTime.Now;
        var khuyenMai = await _api.GetAsync<List<JObject>>("api/promotions") ?? new List<JObject>();
        ViewBag.UuDai = khuyenMai
            .Where(km => km.Value<bool>("trangThai")
                && km.Value<DateTime>("ngayBatDau") <= homNay && km.Value<DateTime>("ngayKetThuc").Date >= homNay.Date)
            .SelectMany(km => (km["productPromotions"]?.ToObject<List<JObject>>() ?? new List<JObject>())
                .Where(pp => pp["product"] is JObject sp && sp.Value<bool?>("trangThai") != false)
                .Select(pp => new
                {
                    SanPham = (JObject)pp["product"]!,
                    PhanTram = km.Value<int>("phanTramGiam"),
                    TenKM = km.Value<string>("tenKM"),
                    DenNgay = km.Value<DateTime>("ngayKetThuc")
                }))
            .GroupBy(x => x.SanPham.Value<int>("productId"))
            .Select(g => g.OrderByDescending(x => x.PhanTram).First()) // một sản phẩm nhiều KM: lấy mức giảm cao nhất
            .Take(8)
            .ToList<dynamic>();
        return View(sanPhamMoi);
    }
    public IActionResult HuongDan() => View();
    public IActionResult ChinhSach() => View();
    public IActionResult Error(int? code) => View(code);
}