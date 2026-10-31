using Backend.API.Data;
using Backend.API.DTOs;
using Backend.API.Models;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Services;

// Gợi ý sản phẩm Top-K theo hành vi từng khách (content-based theo danh mục quan tâm)
// Điểm = 60% mức quan tâm danh mục + 25% điểm đánh giá + 15% độ bán chạy, tất cả chuẩn hoá về 0..1.
public class RecommendationService
{
    // Hành vi càng cũ càng ít trọng số: sau BanRaNgay ngày còn ~1/2
    private const double BanRaNgay = 60;
    // Hành vi ở danh mục con được tính thêm một phần cho danh mục cha (gợi ý rộng hơn một chút)
    private const double TyLeDanhMucCha = 0.5;
    private const double TrongSoDanhMuc = 0.60, TrongSoDanhGia = 0.25, TrongSoBanChay = 0.15;

    private readonly AppDbContext _db;
    public RecommendationService(AppDbContext db) => _db = db;

    // Sản phẩm còn bán được: đang kinh doanh, còn hàng, chưa hết hạn sử dụng
    private IQueryable<Product> SanPhamCoTheGoiY()
    {
        var homNay = DateTime.Today;
        return _db.Products.AsNoTracking()
            .Where(p => p.TrangThai
                && (!p.Inventories.Any() || p.Inventories.Any(i => i.SoLuongTon > 0 && i.ChiNhanh.TrangThai == TrangThaiChiNhanh.HoatDong))
                && (p.HanSuDung == null || p.HanSuDung >= homNay));
    }

    private static ProductViewDto SangDto(Product p, double diemTB) => new()
    {
        ProductId = p.ProductId,
        TenSP = p.TenSP,
        Gia = p.Gia,
        HinhAnh = p.HinhAnh,
        TrangThai = p.TrangThai,
        TenDanhMuc = p.Category?.TenDanhMuc ?? "",
        TenNCC = "",
        SoLuongTon = p.Inventories.Sum(i => i.SoLuongTon),
        BaoHanhThang = p.BaoHanhThang,
        DiemDanhGiaTB = diemTB
    };

    // Danh sách bán chạy (dùng cho khách chưa đăng nhập và để bù khi gợi ý cá nhân không đủ K)
    public async Task<List<ProductViewDto>> BanChayAsync(int k, ICollection<int>? boQua = null)
    {
        boQua ??= new HashSet<int>();
        var daBan = await _db.OrderDetails.AsNoTracking()
            .Where(d => d.Order.TrangThai != OrderStatus.DaHuy)
            .GroupBy(d => d.ProductId)
            .Select(g => new { ProductId = g.Key, SoLuong = g.Sum(x => x.SoLuong) })
            .ToDictionaryAsync(x => x.ProductId, x => x.SoLuong);
        var ds = await SanPhamCoTheGoiY()
            .Where(p => !boQua.Contains(p.ProductId))
            .Include(p => p.Category).Include(p => p.Inventories.Where(i => i.ChiNhanh.TrangThai == TrangThaiChiNhanh.HoatDong))
            .Select(p => new { P = p, DiemTB = p.Reviews.Any() ? p.Reviews.Average(r => (double)r.SoSao) : 0 })
            .ToListAsync();
        return ds.OrderByDescending(x => daBan.GetValueOrDefault(x.P.ProductId))
            .ThenByDescending(x => x.DiemTB)
            .Take(k)
            .Select(x => SangDto(x.P, x.DiemTB))
            .ToList();
    }

    public async Task<List<ProductViewDto>> GetTopKForUserAsync(int userId, int k = 10, int? boQuaProductId = null)
    {
        k = Math.Clamp(k, 1, 50);
        var now = DateTime.Now;

        var hanhVi = await _db.UserBehaviors.AsNoTracking()
            .Where(b => b.UserId == userId)
            .Select(b => new { b.ProductId, b.Product.CategoryId, ChaId = b.Product.Category.DanhMucChaId, b.LoaiHanhVi, b.GiaTri, b.ThoiGian })
            .ToListAsync();

        // Chỉ loại sản phẩm đã mua (và sản phẩm đang xem); sản phẩm mới xem vẫn được gợi ý vì khách có thể đang cân nhắc
        var boQua = hanhVi.Where(b => b.LoaiHanhVi == BehaviorType.Mua).Select(b => b.ProductId).ToHashSet();
        if (boQuaProductId.HasValue) boQua.Add(boQuaProductId.Value);

        if (hanhVi.Count == 0)
            return await BanChayAsync(k, boQua);

        // Mức quan tâm theo danh mục, có suy giảm theo thời gian
        var quanTam = new Dictionary<int, double>();
        foreach (var b in hanhVi)
        {
            var w = b.GiaTri * Math.Pow(0.5, Math.Max(0, (now - b.ThoiGian).TotalDays) / BanRaNgay);
            quanTam[b.CategoryId] = quanTam.GetValueOrDefault(b.CategoryId) + w;
            if (b.ChaId.HasValue) quanTam[b.ChaId.Value] = quanTam.GetValueOrDefault(b.ChaId.Value) + w * TyLeDanhMucCha;
        }
        var maxQuanTam = quanTam.Values.DefaultIfEmpty(0).Max();

        var daBan = await _db.OrderDetails.AsNoTracking()
            .Where(d => d.Order.TrangThai != OrderStatus.DaHuy)
            .GroupBy(d => d.ProductId)
            .Select(g => new { ProductId = g.Key, SoLuong = g.Sum(x => x.SoLuong) })
            .ToDictionaryAsync(x => x.ProductId, x => x.SoLuong);
        var maxBan = daBan.Values.DefaultIfEmpty(0).Max();

        var ungVien = await SanPhamCoTheGoiY()
            .Where(p => !boQua.Contains(p.ProductId))
            .Include(p => p.Category).Include(p => p.Inventories.Where(i => i.ChiNhanh.TrangThai == TrangThaiChiNhanh.HoatDong))
            .Select(p => new { P = p, DiemTB = p.Reviews.Any() ? p.Reviews.Average(r => (double)r.SoSao) : 0 })
            .ToListAsync();

        var ketQua = ungVien
            .Select(x =>
            {
                var qt = quanTam.GetValueOrDefault(x.P.CategoryId);
                if (x.P.Category?.DanhMucChaId is int cha) qt = Math.Max(qt, quanTam.GetValueOrDefault(cha) * TyLeDanhMucCha);
                var diem = TrongSoDanhMuc * (maxQuanTam > 0 ? qt / maxQuanTam : 0)
                         + TrongSoDanhGia * (x.DiemTB / 5)
                         + TrongSoBanChay * (maxBan > 0 ? (double)daBan.GetValueOrDefault(x.P.ProductId) / maxBan : 0);
                return new { x.P, x.DiemTB, Diem = diem, CoQuanTam = qt > 0 };
            })
            .Where(x => x.CoQuanTam)
            .OrderByDescending(x => x.Diem)
            .Take(k)
            .Select(x => SangDto(x.P, x.DiemTB))
            .ToList();

        // Không đủ K (khách đã mua gần hết danh mục quan tâm) -> bù bằng sản phẩm bán chạy, không bao giờ rỗng
        if (ketQua.Count < k)
        {
            var daCo = boQua.Concat(ketQua.Select(x => x.ProductId)).ToHashSet();
            ketQua.AddRange(await BanChayAsync(k - ketQua.Count, daCo));
        }
        return ketQua;
    }

    // Ghi lại sản phẩm đã được gợi ý (để đo hiệu quả trên Dashboard). Mỗi khách - sản phẩm chỉ ghi 1 lần/ngày.
    public async Task GhiNhatKyAsync(int userId, IEnumerable<int> productIds)
    {
        var homNay = DateTime.Today;
        var ids = productIds.Distinct().ToList();
        var daGhi = await _db.RecommendationLogs
            .Where(l => l.UserId == userId && l.ThoiGian >= homNay && ids.Contains(l.ProductId))
            .Select(l => l.ProductId).ToListAsync();
        var moi = ids.Except(daGhi).Select(id => new RecommendationLog { UserId = userId, ProductId = id, ThoiGian = DateTime.Now }).ToList();
        if (moi.Count == 0) return;
        _db.RecommendationLogs.AddRange(moi);
        await _db.SaveChangesAsync();
    }
}
