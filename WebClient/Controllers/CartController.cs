using WebClient.Models;
using WebClient.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace WebClient.Controllers;
public class CartController : Controller
{
    private readonly CartService _cart;
    private readonly ApiClient _api;
    public CartController(CartService cart, ApiClient api) { _cart = cart; _api = api; }
    public async Task<IActionResult> Index()
    {
        var cart = _cart.LayGioHang();
        if (cart.Items.Count > 0)
            ViewBag.UuDai = CartService.UuDaiTotNhat(cart, await _api.GetAsync<List<JObject>>("api/promotions/hieu-luc") ?? new List<JObject>());
        return View(cart);
    }
    [HttpGet, HttpPost]
    public async Task<IActionResult> Them(int productId, int soLuong = 1, int? chiNhanhId = null)
    {
        if (HttpContext.Session.GetString("Token") == null)
        {
            return RedirectToAction("Login", "Account", new { returnUrl = Url.Action("Them", "Cart", new { productId, soLuong, chiNhanhId }) });
        }
        var p = await _api.GetAsync<JObject>($"api/products/{productId}");
        if (p == null) return NotFound();
        IActionResult VeTrangSanPham(string loi)
        {
            TempData["Loi"] = loi;
            return RedirectToAction("Detail", "Products", new { id = productId });
        }

        // API chỉ trả tồn kho của chi nhánh đang hoạt động
        var tonKho = p["inventories"]?.ToObject<List<JObject>>() ?? new List<JObject>();
        var gio = _cart.LayGioHang();
        var daCoTrongGio = gio.Items.FirstOrDefault(i => i.ProductId == productId)?.SoLuong ?? 0;
        // Không chọn chi nhánh (vd. bấm từ link cũ): ưu tiên chi nhánh của giỏ, rồi chi nhánh còn đủ hàng
        chiNhanhId ??= gio.ChiNhanhId
            ?? tonKho.FirstOrDefault(i => i.Value<int>("soLuongTon") >= soLuong)?.Value<int>("chiNhanhId");
        var kho = tonKho.FirstOrDefault(i => i.Value<int>("chiNhanhId") == chiNhanhId);
        if (kho == null) return VeTrangSanPham("Vui lòng chọn một chi nhánh còn hàng.");
        var tenChiNhanh = kho["chiNhanh"]?.Value<string>("tenChiNhanh") ?? $"Chi nhánh {chiNhanhId}";

        if (gio.ChiNhanhId != null && gio.ChiNhanhId != chiNhanhId)
            return VeTrangSanPham($"Giỏ hàng đang lấy hàng tại {gio.TenChiNhanh}. Mỗi đơn chỉ lấy hàng từ một chi nhánh, "
                + "hãy chọn cùng chi nhánh hoặc đặt xong / xoá giỏ hàng hiện tại trước.");
        var ton = kho.Value<int>("soLuongTon");
        if (soLuong < 1 || daCoTrongGio + soLuong > ton)
            return VeTrangSanPham($"{tenChiNhanh} chỉ còn {ton} sản phẩm" + (daCoTrongGio > 0 ? $" (giỏ hàng đã có {daCoTrongGio})." : "."));

        _cart.ThemVaoGio(new CartItem
        {
            ProductId = productId,
            TenSP = p.Value<string>("tenSP")!,
            Gia = p.Value<decimal>("gia"),
            HinhAnh = p.Value<string>("hinhAnh"),
            SoLuong = soLuong,
            ChiNhanhId = chiNhanhId.Value,
            TenChiNhanh = tenChiNhanh
        });
        // Hành vi "thêm vào giỏ" cho mô-đun gợi ý (lỗi ghi nhận không làm hỏng thao tác thêm giỏ)
        try { await _api.PostAsync<object>($"api/products/{productId}/gio-hang", new { }); } catch { }
        TempData["ToastMessage"] = $"Đã thêm {soLuong} sản phẩm vào giỏ hàng!";
        return RedirectToAction("Detail", "Products", new { id = productId });
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult CapNhat(int productId, int soLuong)
    {
        _cart.CapNhatSoLuong(productId, soLuong);
        return RedirectToAction("Index");
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Xoa(int productId)
    {
        _cart.XoaKhoiGio(productId);
        return RedirectToAction("Index");
    }
    [HttpGet]
    public async Task<IActionResult> PhuongXaTheoTinh(int tinhId)
    {
        var list = await _api.GetAsync<List<JObject>>($"api/diachi/phuong-xa/{tinhId}");
        return Content(JsonConvert.SerializeObject(list ?? new List<JObject>()), "application/json");
    }
    [HttpGet]
    public async Task<IActionResult> Checkout()
    {
        if (HttpContext.Session.GetString("Token") == null)
            return RedirectToAction("Login", "Account", new { returnUrl = "/Cart/Checkout" });
        var cart = _cart.LayGioHang();
        if (cart.Items.Count == 0) return RedirectToAction("Index");

        await NapDuLieuCheckoutAsync();

        var vm = new CheckoutVM();
        var profile = await _api.GetAsync<JObject>("api/auth/profile");
        if (profile != null)
        {
            vm.SDTNhan = profile.Value<string>("sdt") ?? "";
            vm.SoNhaTenDuongGiao = profile.Value<string>("soNhaTenDuong") ?? profile.Value<string>("diaChi") ?? "";
            vm.TinhId = profile.Value<int?>("tinhId") ?? 0;
            vm.PhuongXaId = profile.Value<int?>("phuongXaId") ?? 0;
        }

        return View(vm);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(CheckoutVM vm)
    {
        var cart = _cart.LayGioHang();
        if (cart.Items.Count == 0) return RedirectToAction("Index");
        if (!ModelState.IsValid)
        {
            await NapDuLieuCheckoutAsync();
            return View(vm);
        }
        var body = new
        {
            SoNhaTenDuongGiao = vm.SoNhaTenDuongGiao,
            TinhId = vm.TinhId,
            PhuongXaId = vm.PhuongXaId,
            SDTNhan = vm.SDTNhan,
            XacNhanChinhChu = vm.XacNhanChinhChu,
            GhiChu = vm.GhiChu,
            PhuongThucThanhToan = vm.PhuongThucThanhToan,
            PhuongThucGiaoHang = vm.PhuongThucGiaoHang,
            ChiNhanhId = cart.ChiNhanhId,
            PromotionId = vm.PromotionId,
            vm.XuatHoaDon, vm.LoaiNguoiMuaHD, vm.TenNguoiMuaHD, vm.MaSoThueHD, vm.SoDinhDanhHD, vm.DiaChiHD, vm.EmailHD,
            ChiTiet = cart.Items.Select(i => new { ProductId = i.ProductId, SoLuong = i.SoLuong })
        };
        var (thanhCong, loi, order) = await _api.PostAsync<JObject>("api/orders", body);
        if (!thanhCong)
        {
            ViewBag.Loi = ApiClient.DocLoi(loi);
            await NapDuLieuCheckoutAsync();
            return View(vm);
        }
        _cart.XoaHetGio();
        return RedirectToAction("ThanhCong", new { id = order!.Value<int>("orderId") });
    }
    public IActionResult ThanhCong(int id) => View(id);

    // Tra cứu tên, địa chỉ theo MST doanh nghiệp / hộ kinh doanh khi khách bấm nút "Tra cứu" (không gửi số định danh cá nhân).
    // Nguồn cấu hình ở TraCuuMst:Url; để trống thì trang thanh toán ẩn nút tra cứu.
    [HttpGet]
    public async Task<IActionResult> TraCuuMst(string? mst, [FromServices] IHttpClientFactory http, [FromServices] IConfiguration cfg)
    {
        if (HttpContext.Session.GetString("Token") == null) return Unauthorized();
        var mau = cfg["TraCuuMst:Url"];
        var so = System.Text.RegularExpressions.Regex.Replace(mst ?? "", @"[\s.\-]", "");
        if (string.IsNullOrEmpty(mau)) return Json(new { ok = false, message = "Chưa bật tra cứu mã số thuế." });
        if (!System.Text.RegularExpressions.Regex.IsMatch(so, @"^\d{10}(\d{3})?$"))
            return Json(new { ok = false, message = "Mã số thuế gồm 10 số, hoặc 13 số với chi nhánh." });
        try
        {
            var client = http.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(8);
            var kq = JObject.Parse(await client.GetStringAsync(string.Format(mau, so.Length == 13 ? $"{so[..10]}-{so[10..]}" : so)));
            var d = kq["data"];
            if (kq.Value<string>("code") != "00" || d?.Type != JTokenType.Object)
                return Json(new { ok = false, message = "Không tìm thấy mã số thuế này, vui lòng kiểm tra lại hoặc nhập tay." });
            return Json(new { ok = true, ten = d.Value<string>("name"), diaChi = d.Value<string>("address"), trangThai = d.Value<string>("status") });
        }
        catch (Exception)
        {
            return Json(new { ok = false, message = "Không tra cứu được lúc này, vui lòng nhập tay." });
        }
    }

    // Mã giảm giá còn hiệu lực + danh sách tỉnh cho trang thanh toán (dùng cả khi trả lại form bị lỗi)
    private async Task NapDuLieuCheckoutAsync()
    {
        ViewBag.Promotions = await _api.GetAsync<List<JObject>>("api/promotions/hieu-luc") ?? new List<JObject>();
        ViewBag.DanhSachTinh = await _api.GetAsync<List<JObject>>("api/diachi/tinh") ?? new List<JObject>();
    }
}
