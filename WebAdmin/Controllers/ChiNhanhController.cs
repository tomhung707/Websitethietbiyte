using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using WebAdmin.Services;
namespace WebAdmin.Controllers;
public class ChiNhanhController : BaseAdminController
{
    private readonly ApiClient _api;
    public ChiNhanhController(ApiClient api) => _api = api;

    // File Excel đã tải lên được giữ tạm giữa bước "Xem trước" và "Xác nhận nhập"
    private static string ThuMucTam => Path.Combine(Path.GetTempPath(), "medequip-nhapkho");
    private static string? DuongDanTam(string? ma) =>
        Guid.TryParseExact(ma, "N", out var g) ? Path.Combine(ThuMucTam, g.ToString("N") + ".xlsx") : null;

    public async Task<IActionResult> Index()
    {
        var data = await _api.GetAsync<JObject>("api/chinhanh");
        if (data == null) TempData["Loi"] = "Không tải được danh sách chi nhánh.";
        return View(data?["danhSach"]?.ToObject<List<JObject>>() ?? new List<JObject>());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string tenChiNhanh, string? diaChi, string? sdt)
    {
        var (ok, loi, cn) = await _api.PostAsync<JObject>("api/chinhanh", new { TenChiNhanh = tenChiNhanh, DiaChi = diaChi, SDT = sdt });
        if (!ok) { TempData["Loi"] = "Không tạo được chi nhánh: " + ApiClient.DocLoi(loi); return RedirectToAction(nameof(Index)); }
        TempData["Thanhcong"] = $"Đã tạo {tenChiNhanh}. Bước tiếp theo: nhập file Excel tồn kho để mở bán.";
        return RedirectToAction(nameof(NhapExcel), new { id = cn!.Value<int>("chiNhanhId") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, string tenChiNhanh, string? diaChi, string? sdt)
    {
        var (ok, loi) = await _api.PutAsync($"api/chinhanh/{id}", new { TenChiNhanh = tenChiNhanh, DiaChi = diaChi, SDT = sdt });
        if (ok) TempData["Thanhcong"] = "Đã cập nhật thông tin chi nhánh.";
        else TempData["Loi"] = "Cập nhật thất bại: " + ApiClient.DocLoi(loi);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DoiTrangThai(int id, string trangThai)
    {
        var (ok, loi) = await _api.PutAsync($"api/chinhanh/{id}/trang-thai", new { TrangThai = trangThai });
        if (ok) TempData["Thanhcong"] = trangThai == "HoatDong" ? "Chi nhánh đã mở bán trở lại." : "Đã tạm ngưng chi nhánh, khách sẽ không chọn được chi nhánh này.";
        else TempData["Loi"] = ApiClient.DocLoi(loi);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> MauExcel(int? id)
    {
        var bytes = await _api.GetBytesAsync($"api/chinhanh/mau-excel?chiNhanhId={id}");
        if (bytes == null) { TempData["Loi"] = "Không tải được file mẫu."; return RedirectToAction(nameof(Index)); }
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"MauNhapKho_ChiNhanh{id}_{DateTime.Now:yyyyMMdd}.xlsx");
    }

    public async Task<IActionResult> NhapExcel(int id)
    {
        var cn = await _api.GetAsync<JObject>($"api/chinhanh/{id}");
        if (cn == null) { TempData["Loi"] = "Không tìm thấy chi nhánh hoặc bạn không có quyền."; return RedirectToAction(nameof(Index)); }
        ViewBag.ChiNhanh = cn;
        ViewBag.LichSu = await _api.GetAsync<List<JObject>>($"api/chinhanh/{id}/lich-su-nhap") ?? new List<JObject>();
        return View();
    }

    // Bước 1: tải file lên -> API kiểm tra, chưa ghi gì
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> XemTruoc(int id, IFormFile? file, string cheDo = "DatLai")
    {
        if (file == null || file.Length == 0) { TempData["Loi"] = "Vui lòng chọn file Excel (.xlsx)."; return RedirectToAction(nameof(NhapExcel), new { id }); }
        Directory.CreateDirectory(ThuMucTam);
        // Dọn file của những lần xem trước bị bỏ dở
        foreach (var cu in Directory.GetFiles(ThuMucTam, "*.xlsx").Where(f => System.IO.File.GetCreationTime(f) < DateTime.Now.AddDays(-1)))
            System.IO.File.Delete(cu);
        var ma = Guid.NewGuid().ToString("N");
        var duongDan = DuongDanTam(ma)!;
        await using (var fs = System.IO.File.Create(duongDan)) await file.CopyToAsync(fs);

        await using var doc = System.IO.File.OpenRead(duongDan);
        var (ok, json) = await _api.PostFileAsync($"api/chinhanh/{id}/nhap-excel", doc, file.FileName,
            new() { ["cheDo"] = cheDo, ["xemTruoc"] = "true" });
        if (!ok) { System.IO.File.Delete(duongDan); TempData["Loi"] = ApiClient.DocLoi(json); return RedirectToAction(nameof(NhapExcel), new { id }); }

        var kq = JObject.Parse(json);
        // File lỗi không thể xác nhận nên không cần giữ lại
        if (kq.Value<int>("soLoi") > 0 || kq["loiChung"]?.Type == JTokenType.String) System.IO.File.Delete(duongDan);
        ViewBag.ChiNhanh = await _api.GetAsync<JObject>($"api/chinhanh/{id}");
        ViewBag.LichSu = new List<JObject>();
        ViewBag.KetQua = kq;
        ViewBag.MaFile = ma;
        ViewBag.TenFile = file.FileName;
        return View(nameof(NhapExcel));
    }

    // Bước 2: xác nhận -> gửi lại đúng file đã xem trước để API ghi trong 1 transaction
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> XacNhan(int id, string maFile, string tenFile, string cheDo)
    {
        var duongDan = DuongDanTam(maFile);
        if (duongDan == null || !System.IO.File.Exists(duongDan))
        {
            TempData["Loi"] = "File tạm đã hết hạn, vui lòng tải lại file Excel.";
            return RedirectToAction(nameof(NhapExcel), new { id });
        }
        string json; bool ok;
        await using (var doc = System.IO.File.OpenRead(duongDan))
            (ok, json) = await _api.PostFileAsync($"api/chinhanh/{id}/nhap-excel", doc, tenFile,
                new() { ["cheDo"] = cheDo, ["xemTruoc"] = "false" });
        System.IO.File.Delete(duongDan);

        if (!ok) { TempData["Loi"] = ApiClient.DocLoi(json); return RedirectToAction(nameof(NhapExcel), new { id }); }
        var kq = JObject.Parse(json);
        if (kq.Value<bool>("daLuu"))
        {
            TempData["Thanhcong"] = $"Đã nhập {kq["soCapNhat"]} dòng tồn kho, {kq["soSanPhamMoi"]} sản phẩm mới, {kq["soDanhMucMoi"]} danh mục mới."
                + (kq.Value<bool>("kichHoatChiNhanh") ? " Chi nhánh đã chuyển sang Hoạt động." : "");
            return RedirectToAction("Index", "Inventory", new { chiNhanhId = id });
        }
        TempData["Loi"] = kq.Value<string>("loiChung") ?? $"File có {kq["soLoi"]} dòng lỗi, chưa nhập. Vui lòng kiểm tra lại.";
        return RedirectToAction(nameof(NhapExcel), new { id });
    }
}
