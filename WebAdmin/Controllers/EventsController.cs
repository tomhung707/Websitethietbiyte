using WebAdmin.Models;
using WebAdmin.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;

namespace WebAdmin.Controllers;

public class EventsController : BaseAdminController
{
    private readonly ApiClient _api;

    public EventsController(ApiClient api) => _api = api;

    public async Task<IActionResult> Index()
    {
        var data = await _api.GetAsync<List<JObject>>("api/events");
        return View(data ?? new List<JObject>());
    }

    // Danh mục + sản phẩm (chỉ id, tên, danh mục) cho ô chọn đường dẫn banner; nạp lại mỗi lần trả form
    private async Task<IActionResult> FormAsync(EventVM vm)
    {
        ViewBag.Categories = await _api.GetAsync<List<JObject>>("api/categories") ?? new List<JObject>();
        var productsRes = await _api.GetAsync<JObject>("api/products?pageSize=1000");
        ViewBag.Products = (productsRes?["items"]?.ToObject<List<JObject>>() ?? new List<JObject>())
            .Select(p => new { productId = p.Value<int>("productId"), tenSP = p.Value<string>("tenSP"), categoryId = p.Value<int>("categoryId") });
        return View(vm);
    }

    public Task<IActionResult> Create() => FormAsync(new EventVM());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EventVM vm)
    {
        if (!ModelState.IsValid)
            return await FormAsync(vm);

        if (vm.HinhAnhUpload != null)
        {
            var (urls, loiAnh) = await _api.UploadAnhAsync("events", new[] { vm.HinhAnhUpload });
            if (loiAnh != null)
            {
                ModelState.AddModelError("HinhAnhUpload", ApiClient.DocLoi(loiAnh));
                return await FormAsync(vm);
            }
            vm.HinhAnh = urls.First();
        }
        else
        {
            ModelState.AddModelError("HinhAnhUpload", "Vui lòng chọn ảnh sự kiện");
            return await FormAsync(vm);
        }
        
        var apiPayload = new
        {
            vm.EventId,
            vm.TenSuKien,
            vm.HinhAnh,
            vm.DuongDan,
            vm.NgayBatDau,
            vm.NgayKetThuc,
            vm.TrangThai
        };
        var (ok, loi, result) = await _api.PostAsync<JObject>("api/events", apiPayload);
        if (ok)
        {
            TempData["Thanhcong"] = "Thêm sự kiện thành công!";
            return RedirectToAction("Index");
        }
        
        TempData["Loi"] = ApiClient.DocLoi(loi);
        return await FormAsync(vm);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var evt = await _api.GetAsync<JObject>($"api/events/{id}");
        if (evt == null) return NotFound();
        
        var vm = new EventVM
        {
            EventId = (int)evt["eventId"]!,
            TenSuKien = evt["tenSuKien"]?.ToString() ?? "",
            HinhAnh = evt["hinhAnh"]?.ToString(),
            DuongDan = evt["duongDan"]?.ToString(),
            NgayBatDau = (DateTime)evt["ngayBatDau"]!,
            NgayKetThuc = (DateTime)evt["ngayKetThuc"]!,
            TrangThai = (bool)evt["trangThai"]!
        };
        return await FormAsync(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EventVM vm)
    {
        if (id != vm.EventId) return BadRequest();

        if (!ModelState.IsValid)
            return await FormAsync(vm);

        if (vm.HinhAnhUpload != null)
        {
            var (urls, loiAnh) = await _api.UploadAnhAsync("events", new[] { vm.HinhAnhUpload });
            if (loiAnh != null)
            {
                ModelState.AddModelError("HinhAnhUpload", ApiClient.DocLoi(loiAnh));
                return await FormAsync(vm);
            }
            vm.HinhAnh = urls.First();
        }
        
        var apiPayload = new
        {
            vm.EventId,
            vm.TenSuKien,
            vm.HinhAnh,
            vm.DuongDan,
            vm.NgayBatDau,
            vm.NgayKetThuc,
            vm.TrangThai
        };
        var (ok, loi) = await _api.PutAsync($"api/events/{id}", apiPayload);
        if (ok)
        {
            TempData["Thanhcong"] = "Cập nhật sự kiện thành công!";
            return RedirectToAction("Index");
        }
        
        TempData["Loi"] = ApiClient.DocLoi(loi);
        return await FormAsync(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var (ok, loi) = await _api.DeleteAsync($"api/events/{id}");
        if (ok)
            return Json(new { success = true });
        return Json(new { success = false, message = loi });
    }
}
