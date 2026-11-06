using Backend.API.Data;
using Backend.API.DTOs;
using Backend.API.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
namespace Backend.API.Services;

// Tham số của thuật toán gợi ý. Giá trị mặc định là bộ đang chạy trên hệ thống (chọn theo thực nghiệm Chương 5).
public record ThamSoGoiY
{
    // Trọng số 4 thành phần của điểm, tổng bằng 1
    public double TrongSoDanhMuc { get; init; } = 0.60;   // mức quan tâm theo danh mục (Content-Based)
    public double TrongSoCF { get; init; } = 0.30;        // độ tương đồng sản phẩm từ hành vi (Item-Based CF)
    public double TrongSoDanhGia { get; init; } = 0.0625;
    public double TrongSoBanChay { get; init; } = 0.0375;
    // Hành vi càng cũ càng ít trọng số: sau BanRaNgay ngày còn 1/2 (null = không suy giảm)
    public double? BanRaNgay { get; init; } = 60;
    // Hành vi ở danh mục con được tính thêm một phần cho danh mục cha (0 = không lan truyền)
    public double TyLeDanhMucCha { get; init; } = 0.5;
    // Số sản phẩm láng giềng giữ lại cho mỗi sản phẩm khi tính Item-Based CF
    public int SoLangGieng { get; init; } = 30;
}

// Một hành vi của khách đưa vào thuật toán
public record HanhViGoiY(int ProductId, string LoaiHanhVi, double GiaTri, DateTime ThoiGian);

// Thông tin sản phẩm cần cho việc chấm điểm
public record SanPhamGoiY(int ProductId, int CategoryId, int? DanhMucChaId, double DiemDanhGiaTB, int SoLuongDaBan);

// Gợi ý sản phẩm Top-K kết hợp hai nguồn tín hiệu:
//  - Content-Based: mức quan tâm của khách theo cây danh mục, có suy giảm theo thời gian;
//  - Item-Based CF: sản phẩm thường được cùng những khách khác quan tâm với sản phẩm khách đã tương tác;
// cộng thêm hai tín hiệu chung là điểm đánh giá và độ bán chạy. Khách mới (cold-start) nhận danh sách bán chạy,
// sản phẩm mới chưa có tương tác vẫn được gợi ý qua thành phần danh mục.
public class RecommendationService
{
    private static readonly TimeSpan ThoiGianCacheTuongDong = TimeSpan.FromMinutes(10);
    private const string KhoaCacheTuongDong = "goi-y:do-tuong-dong";

    private readonly AppDbContext _db;
    private readonly IMemoryCache? _cache;
    public ThamSoGoiY ThamSo { get; }

    public RecommendationService(AppDbContext db, IMemoryCache? cache = null)
    {
        _db = db;
        _cache = cache;
        ThamSo = new ThamSoGoiY();
    }

    // ===================== Phần tính toán thuần (không truy cập CSDL) =====================

    // Ma trận độ tương đồng cosine giữa các sản phẩm, tính từ ma trận tương tác khách × sản phẩm.
    // r(u, i) = ln(1 + tổng trọng số hành vi của u trên i): giảm ảnh hưởng của việc xem đi xem lại nhiều lần.
    // sim(i, j) = Σ_u r(u,i)·r(u,j) / (‖r(·,i)‖·‖r(·,j)‖). Mỗi sản phẩm chỉ giữ soLangGieng láng giềng gần nhất.
    public static Dictionary<int, List<(int ProductId, double DoTuongDong)>> TinhDoTuongDong(
        IEnumerable<(int UserId, int ProductId, double GiaTri)> tuongTac, int soLangGieng)
    {
        var theoKhach = tuongTac
            .GroupBy(t => (t.UserId, t.ProductId))
            .Select(g => (g.Key.UserId, g.Key.ProductId, R: Math.Log(1 + g.Sum(x => x.GiaTri))))
            .GroupBy(t => t.UserId)
            .ToList();

        var chuan = new Dictionary<int, double>();
        var tich = new Dictionary<(int, int), double>();
        foreach (var khach in theoKhach)
        {
            var ds = khach.ToList();
            foreach (var a in ds) chuan[a.ProductId] = chuan.GetValueOrDefault(a.ProductId) + a.R * a.R;
            for (int x = 0; x < ds.Count; x++)
                for (int y = x + 1; y < ds.Count; y++)
                {
                    var (i, j) = ds[x].ProductId < ds[y].ProductId ? (ds[x].ProductId, ds[y].ProductId) : (ds[y].ProductId, ds[x].ProductId);
                    tich[(i, j)] = tich.GetValueOrDefault((i, j)) + ds[x].R * ds[y].R;
                }
        }

        var langGieng = new Dictionary<int, List<(int, double)>>();
        foreach (var ((i, j), t) in tich)
        {
            var sim = t / (Math.Sqrt(chuan[i]) * Math.Sqrt(chuan[j]));
            if (sim <= 0) continue;
            (langGieng.TryGetValue(i, out var li) ? li : langGieng[i] = new()).Add((j, sim));
            (langGieng.TryGetValue(j, out var lj) ? lj : langGieng[j] = new()).Add((i, sim));
        }
        return langGieng.ToDictionary(kv => kv.Key,
            kv => kv.Value.OrderByDescending(x => x.Item2).Take(soLangGieng).ToList());
    }

    // Xếp hạng ứng viên cho một khách. Trả về tối đa k mã sản phẩm có điểm cao nhất (chưa bù bán chạy).
    public static List<int> XepHang(
        IReadOnlyCollection<HanhViGoiY> hanhVi,
        IReadOnlyDictionary<int, SanPhamGoiY> ungVien,
        IReadOnlyDictionary<int, SanPhamGoiY> tatCaSanPham,
        IReadOnlyDictionary<int, List<(int ProductId, double DoTuongDong)>> doTuongDong,
        ThamSoGoiY ts, int k, ISet<int> boQua, DateTime now)
    {
        // 1. Trọng số hiệu dụng của từng hành vi (suy giảm theo thời gian)
        double TrongSo(HanhViGoiY b) => ts.BanRaNgay is double h
            ? b.GiaTri * Math.Pow(0.5, Math.Max(0, (now - b.ThoiGian).TotalDays) / h)
            : b.GiaTri;

        // 2. Hồ sơ quan tâm theo danh mục (Content-Based) và theo từng sản phẩm (đầu vào của CF)
        var quanTam = new Dictionary<int, double>();
        var theoSanPham = new Dictionary<int, double>();
        foreach (var b in hanhVi)
        {
            if (!tatCaSanPham.TryGetValue(b.ProductId, out var sp)) continue;
            var w = TrongSo(b);
            quanTam[sp.CategoryId] = quanTam.GetValueOrDefault(sp.CategoryId) + w;
            if (sp.DanhMucChaId is int cha && ts.TyLeDanhMucCha > 0)
                quanTam[cha] = quanTam.GetValueOrDefault(cha) + w * ts.TyLeDanhMucCha;
            theoSanPham[b.ProductId] = theoSanPham.GetValueOrDefault(b.ProductId) + w;
        }

        // 3. Điểm CF: cf(p) = Σ_j sim(p, j)·w(u, j) với j là sản phẩm khách đã tương tác
        var cf = new Dictionary<int, double>();
        if (ts.TrongSoCF > 0)
            foreach (var (j, wj) in theoSanPham)
                if (doTuongDong.TryGetValue(j, out var ds))
                    foreach (var (p, sim) in ds)
                        cf[p] = cf.GetValueOrDefault(p) + sim * wj;

        var maxQuanTam = quanTam.Values.DefaultIfEmpty(0).Max();
        var maxCf = ungVien.Keys.Where(p => !boQua.Contains(p)).Select(p => cf.GetValueOrDefault(p)).DefaultIfEmpty(0).Max();
        var maxBan = tatCaSanPham.Values.Select(p => p.SoLuongDaBan).DefaultIfEmpty(0).Max();

        // 4. Chấm điểm: chỉ giữ ứng viên có ít nhất một tín hiệu cá nhân (danh mục hoặc CF)
        return ungVien.Values
            .Where(p => !boQua.Contains(p.ProductId))
            .Select(p =>
            {
                var qt = quanTam.GetValueOrDefault(p.CategoryId);
                if (p.DanhMucChaId is int cha) qt = Math.Max(qt, quanTam.GetValueOrDefault(cha) * ts.TyLeDanhMucCha);
                var c = cf.GetValueOrDefault(p.ProductId);
                // Sản phẩm mới chưa có tương tác nào (không có trong ma trận tương đồng) thì không thể có điểm CF.
                // Khi đó trọng số CF được dồn sang thành phần danh mục để sản phẩm mới không bị lép vế (cold-start sản phẩm).
                var spMoi = !doTuongDong.ContainsKey(p.ProductId);
                var wDanhMuc = spMoi ? ts.TrongSoDanhMuc + ts.TrongSoCF : ts.TrongSoDanhMuc;
                var wCf = spMoi ? 0 : ts.TrongSoCF;
                var diem = wDanhMuc * (maxQuanTam > 0 ? qt / maxQuanTam : 0)
                         + wCf * (maxCf > 0 ? c / maxCf : 0)
                         + ts.TrongSoDanhGia * (p.DiemDanhGiaTB / 5)
                         + ts.TrongSoBanChay * (maxBan > 0 ? (double)p.SoLuongDaBan / maxBan : 0);
                return (p.ProductId, Diem: diem, CoTinHieu: qt > 0 || (ts.TrongSoCF > 0 && c > 0));
            })
            .Where(x => x.CoTinHieu)
            .OrderByDescending(x => x.Diem).ThenBy(x => x.ProductId)
            .Take(k)
            .Select(x => x.ProductId)
            .ToList();
    }

    // Danh sách bán chạy: sắp theo số lượng bán rồi đến điểm đánh giá
    public static List<int> XepHangBanChay(IEnumerable<SanPhamGoiY> ungVien, int k, ISet<int> boQua)
        => ungVien.Where(p => !boQua.Contains(p.ProductId))
            .OrderByDescending(p => p.SoLuongDaBan).ThenByDescending(p => p.DiemDanhGiaTB).ThenBy(p => p.ProductId)
            .Take(k).Select(p => p.ProductId).ToList();

    // ===================== Phần đọc dữ liệu từ CSDL =====================

    // Sản phẩm còn bán được: đang kinh doanh, còn hàng, chưa hết hạn sử dụng
    private IQueryable<Product> SanPhamCoTheGoiY()
    {
        var homNay = DateTime.Today;
        return _db.Products.AsNoTracking()
            .Where(p => p.TrangThai
                && (!p.Inventories.Any() || p.Inventories.Any(i => i.SoLuongTon > 0 && i.ChiNhanh.TrangThai == TrangThaiChiNhanh.HoatDong))
                && (p.HanSuDung == null || p.HanSuDung >= homNay));
    }

    private async Task<Dictionary<int, int>> SoLuongDaBanAsync()
        => await _db.OrderDetails.AsNoTracking()
            .Where(d => d.Order.TrangThai != OrderStatus.DaHuy)
            .GroupBy(d => d.ProductId)
            .Select(g => new { ProductId = g.Key, SoLuong = g.Sum(x => x.SoLuong) })
            .ToDictionaryAsync(x => x.ProductId, x => x.SoLuong);

    // Độ tương đồng giữa các sản phẩm tính trên toàn bộ hành vi, lưu cache 10 phút
    // (ma trận thay đổi chậm, không cần tính lại mỗi lần khách mở trang)
    private async Task<Dictionary<int, List<(int ProductId, double DoTuongDong)>>> DoTuongDongAsync()
    {
        if (_cache != null && _cache.TryGetValue(KhoaCacheTuongDong, out Dictionary<int, List<(int, double)>>? daCo) && daCo != null)
            return daCo;
        var tuongTac = await _db.UserBehaviors.AsNoTracking()
            .Select(b => new { b.UserId, b.ProductId, b.GiaTri })
            .ToListAsync();
        var kq = TinhDoTuongDong(tuongTac.Select(t => (t.UserId, t.ProductId, t.GiaTri)), ThamSo.SoLangGieng);
        _cache?.Set(KhoaCacheTuongDong, kq, ThoiGianCacheTuongDong);
        return kq;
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

    private async Task<List<(Product P, double DiemTB)>> NapUngVienAsync()
        => (await SanPhamCoTheGoiY()
            .Include(p => p.Category).Include(p => p.Inventories.Where(i => i.ChiNhanh.TrangThai == TrangThaiChiNhanh.HoatDong))
            .Select(p => new { P = p, DiemTB = p.Reviews.Any() ? p.Reviews.Average(r => (double)r.SoSao) : 0 })
            .ToListAsync())
            .Select(x => (x.P, x.DiemTB)).ToList();

    // Danh sách bán chạy (dùng cho khách chưa đăng nhập và để bù khi gợi ý cá nhân không đủ K)
    public async Task<List<ProductViewDto>> BanChayAsync(int k, ICollection<int>? boQua = null)
    {
        var daBan = await SoLuongDaBanAsync();
        var ds = await NapUngVienAsync();
        var theoId = ds.ToDictionary(x => x.P.ProductId);
        var ids = XepHangBanChay(ds.Select(x => new SanPhamGoiY(x.P.ProductId, x.P.CategoryId, x.P.Category?.DanhMucChaId, x.DiemTB, daBan.GetValueOrDefault(x.P.ProductId))),
            k, boQua as ISet<int> ?? (boQua ?? new HashSet<int>()).ToHashSet());
        return ids.Select(id => SangDto(theoId[id].P, theoId[id].DiemTB)).ToList();
    }

    public async Task<List<ProductViewDto>> GetTopKForUserAsync(int userId, int k = 10, int? boQuaProductId = null)
    {
        k = Math.Clamp(k, 1, 50);
        var hanhVi = await _db.UserBehaviors.AsNoTracking()
            .Where(b => b.UserId == userId)
            .Select(b => new HanhViGoiY(b.ProductId, b.LoaiHanhVi, b.GiaTri, b.ThoiGian))
            .ToListAsync();

        // Chỉ loại sản phẩm đã mua (và sản phẩm đang xem); sản phẩm mới xem vẫn được gợi ý vì khách có thể đang cân nhắc
        var boQua = hanhVi.Where(b => b.LoaiHanhVi == BehaviorType.Mua).Select(b => b.ProductId).ToHashSet();
        if (boQuaProductId.HasValue) boQua.Add(boQuaProductId.Value);

        // Khởi đầu lạnh: khách chưa có hành vi nào -> sản phẩm bán chạy
        if (hanhVi.Count == 0)
            return await BanChayAsync(k, boQua);

        var daBan = await SoLuongDaBanAsync();
        var ungVienDb = await NapUngVienAsync();
        var theoId = ungVienDb.ToDictionary(x => x.P.ProductId);
        var ungVien = ungVienDb.ToDictionary(x => x.P.ProductId,
            x => new SanPhamGoiY(x.P.ProductId, x.P.CategoryId, x.P.Category?.DanhMucChaId, x.DiemTB, daBan.GetValueOrDefault(x.P.ProductId)));

        // Sản phẩm khách từng tương tác có thể đã ngừng bán nhưng vẫn cần để biết danh mục quan tâm
        var tatCa = new Dictionary<int, SanPhamGoiY>(ungVien);
        var thieu = hanhVi.Select(b => b.ProductId).Where(id => !tatCa.ContainsKey(id)).Distinct().ToList();
        if (thieu.Count > 0)
            foreach (var p in await _db.Products.AsNoTracking().Where(p => thieu.Contains(p.ProductId))
                         .Select(p => new { p.ProductId, p.CategoryId, p.Category.DanhMucChaId }).ToListAsync())
                tatCa[p.ProductId] = new SanPhamGoiY(p.ProductId, p.CategoryId, p.DanhMucChaId, 0, daBan.GetValueOrDefault(p.ProductId));

        var doTuongDong = await DoTuongDongAsync();
        var ids = XepHang(hanhVi, ungVien, tatCa, doTuongDong, ThamSo, k, boQua, DateTime.Now);
        var ketQua = ids.Select(id => SangDto(theoId[id].P, theoId[id].DiemTB)).ToList();

        // Không đủ K (khách đã mua gần hết nhóm quan tâm) -> bù bằng sản phẩm bán chạy, không bao giờ rỗng
        if (ketQua.Count < k)
        {
            var daCo = boQua.Concat(ids).ToHashSet();
            ketQua.AddRange(XepHangBanChay(ungVien.Values, k - ketQua.Count, daCo).Select(id => SangDto(theoId[id].P, theoId[id].DiemTB)));
        }
        return ketQua;
    }

    // Gợi ý theo sản phẩm đang xem (dùng cho khách chưa đăng nhập ở trang chi tiết): hệ thống không biết khách là ai
    // nhưng biết khách đang xem gì. Thứ tự: sản phẩm thường được quan tâm cùng (láng giềng trong ma trận độ tương đồng),
    // rồi sản phẩm cùng danh mục, cuối cùng bù bằng sản phẩm bán chạy.
    public static List<int> XepHangTheoSanPham(int productId, IReadOnlyDictionary<int, SanPhamGoiY> ungVien,
        IReadOnlyDictionary<int, List<(int ProductId, double DoTuongDong)>> doTuongDong, int k)
    {
        var kq = new List<int>();
        if (doTuongDong.TryGetValue(productId, out var langGieng))
            kq.AddRange(langGieng.Where(x => x.ProductId != productId && ungVien.ContainsKey(x.ProductId))
                .OrderByDescending(x => x.DoTuongDong).ThenBy(x => x.ProductId).Select(x => x.ProductId).Take(k));
        if (kq.Count < k && ungVien.TryGetValue(productId, out var dangXem))
            kq.AddRange(ungVien.Values
                .Where(p => p.ProductId != productId && !kq.Contains(p.ProductId) && p.CategoryId == dangXem.CategoryId)
                .OrderByDescending(p => p.SoLuongDaBan).ThenByDescending(p => p.DiemDanhGiaTB).ThenBy(p => p.ProductId)
                .Take(k - kq.Count).Select(p => p.ProductId));
        if (kq.Count < k)
            kq.AddRange(XepHangBanChay(ungVien.Values, k - kq.Count, kq.Append(productId).ToHashSet()));
        return kq;
    }

    public async Task<List<ProductViewDto>> GoiYTheoSanPhamAsync(int productId, int k)
    {
        k = Math.Clamp(k, 1, 50);
        var daBan = await SoLuongDaBanAsync();
        var ungVienDb = await NapUngVienAsync();
        var theoId = ungVienDb.ToDictionary(x => x.P.ProductId);
        var ungVien = ungVienDb.ToDictionary(x => x.P.ProductId,
            x => new SanPhamGoiY(x.P.ProductId, x.P.CategoryId, x.P.Category?.DanhMucChaId, x.DiemTB, daBan.GetValueOrDefault(x.P.ProductId)));
        // Sản phẩm đang xem có thể đã hết hàng nên không nằm trong ứng viên, vẫn cần danh mục của nó
        if (!ungVien.ContainsKey(productId))
        {
            var sp = await _db.Products.AsNoTracking().Where(p => p.ProductId == productId)
                .Select(p => new { p.ProductId, p.CategoryId, p.Category.DanhMucChaId }).FirstOrDefaultAsync();
            if (sp == null) return await BanChayAsync(k);
            var tam = new Dictionary<int, SanPhamGoiY>(ungVien) { [productId] = new SanPhamGoiY(sp.ProductId, sp.CategoryId, sp.DanhMucChaId, 0, 0) };
            return XepHangTheoSanPham(productId, tam, await DoTuongDongAsync(), k)
                .Where(theoId.ContainsKey).Select(id => SangDto(theoId[id].P, theoId[id].DiemTB)).ToList();
        }
        var ids = XepHangTheoSanPham(productId, ungVien, await DoTuongDongAsync(), k);
        return ids.Select(id => SangDto(theoId[id].P, theoId[id].DiemTB)).ToList();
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
