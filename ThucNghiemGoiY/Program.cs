// Thực nghiệm đánh giá ngoại tuyến mô-đun gợi ý Top-K (Chương 5 của báo cáo).
// Mọi phương án dựa trên hành vi đều gọi đúng hàm RecommendationService.XepHang đang chạy trong Backend.API,
// nên kết quả phản ánh mã nguồn thật chứ không phải một bản cài đặt lại.
//
// Cách chạy:  dotnet run --project ThucNghiemGoiY -c Release -- "<chuỗi kết nối SQL Server>" <thư mục kết quả>
using System.Globalization;
using System.Text;
using System.Text.Json;
using Backend.API.Models;
using Backend.API.Services;
using Microsoft.Data.SqlClient;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
var chuoiKetNoi = args.Length > 0 ? args[0]
    : @"Server=.\SQLEXPRESS;Database=WebsiteTrangThietBiYTe;Trusted_Connection=True;TrustServerCertificate=True;";
var thuMucKetQua = args.Length > 1 ? args[1] : "ket-qua";
Directory.CreateDirectory(thuMucKetQua);

var catalog = await DuLieu.NapAsync(chuoiKetNoi);
Console.WriteLine($"Đã nạp {catalog.SanPham.Count} sản phẩm, {catalog.HanhVi.Count} hành vi");

var ketQua = new Dictionary<string, object>();
ketQua["thongKe"] = catalog.ThongKe;

// ---------------- Các phương án so sánh ----------------
var thamSoChon = new ThamSoGoiY(); // bộ tham số đang dùng trong hệ thống
var phuongAn = new List<PhuongAn>
{
    PhuongAn.NgauNhien(),
    PhuongAn.BanChay(),
    PhuongAn.BanThao(),
    PhuongAn.TheoThamSo("Content-Based (bản trước, 0,60/0,25/0,15)", new ThamSoGoiY { TrongSoDanhMuc = 0.60, TrongSoCF = 0, TrongSoDanhGia = 0.25, TrongSoBanChay = 0.15 }),
    PhuongAn.TheoThamSo("Content-Based (0,90/0,0625/0,0375)", new ThamSoGoiY { TrongSoDanhMuc = 0.90, TrongSoCF = 0, TrongSoDanhGia = 0.0625, TrongSoBanChay = 0.0375 }),
    PhuongAn.TheoThamSo("Item-Based CF thuần", new ThamSoGoiY { TrongSoDanhMuc = 0, TrongSoCF = 0.90, TrongSoDanhGia = 0.0625, TrongSoBanChay = 0.0375 }),
    PhuongAn.TheoThamSo("Kết hợp, bỏ suy giảm thời gian", thamSoChon with { BanRaNgay = null }),
    PhuongAn.TheoThamSo("Kết hợp, bỏ lan truyền danh mục cha", thamSoChon with { TyLeDanhMucCha = 0 }),
    PhuongAn.TheoThamSo("Kết hợp (cài đặt hiện tại)", thamSoChon),
};
int[] cacK = { 4, 6, 10 };
int[] hatGiong = { 1, 2, 3, 4, 5 };
var kichBan = new[] { KichBan.ChonDeu, KichBan.UuTienPhoBien, KichBan.MuaKem };

// ---------------- 1. So sánh các phương án trên dữ liệu mô phỏng ----------------
var bangSoSanh = new Dictionary<string, object>();
foreach (var kb in kichBan)
{
    var tong = phuongAn.ToDictionary(p => p.Ten, _ => new ChiSo());
    foreach (var seed in hatGiong)
    {
        var mp = MoPhong.Sinh(catalog, kb, seed);
        foreach (var pa in phuongAn) tong[pa.Ten].Cong(DanhGia.Chay(mp, pa, cacK, seed));
    }
    bangSoSanh[kb.ToString()] = tong.ToDictionary(x => x.Key, x => x.Value.TrungBinh(hatGiong.Length));
    Console.WriteLine($"Xong kịch bản {kb}");
}
ketQua["soSanh"] = bangSoSanh;

// ---------------- 2. Độ nhạy: tỷ lệ giữa Content-Based và CF ----------------
var doNhayCF = new List<object>();
for (int i = 0; i <= 9; i++)
{
    var beta = i / 10.0;
    var ts = thamSoChon with { TrongSoDanhMuc = Math.Round(0.9 - beta, 2), TrongSoCF = beta };
    var pa = PhuongAn.TheoThamSo($"{ts.TrongSoDanhMuc:0.00}/{beta:0.00}", ts);
    var dong = new Dictionary<string, object> { ["trongSoDanhMuc"] = ts.TrongSoDanhMuc, ["trongSoCF"] = beta };
    foreach (var kb in kichBan)
    {
        var c = new ChiSo();
        foreach (var seed in hatGiong) c.Cong(DanhGia.Chay(MoPhong.Sinh(catalog, kb, seed), pa, cacK, seed));
        var tb = c.TrungBinh(hatGiong.Length);
        dong[$"{kb}_HR6"] = tb["HR@6"]; dong[$"{kb}_NDCG6"] = tb["NDCG@6"]; dong[$"{kb}_HR10"] = tb["HR@10"];
    }
    doNhayCF.Add(dong);
    Console.WriteLine($"Độ nhạy CF beta={beta}");
}
ketQua["doNhayCF"] = doNhayCF;

// ---------------- 3. Độ nhạy: thời gian bán rã ----------------
var doNhayBanRa = new List<object>();
foreach (double? h in new double?[] { 15, 30, 60, 120, null })
{
    var pa = PhuongAn.TheoThamSo($"H={h}", thamSoChon with { BanRaNgay = h });
    var dong = new Dictionary<string, object> { ["banRaNgay"] = h?.ToString() ?? "Không suy giảm" };
    foreach (var kb in new[] { KichBan.UuTienPhoBien, KichBan.MuaKem })
    {
        var c = new ChiSo();
        foreach (var seed in hatGiong) c.Cong(DanhGia.Chay(MoPhong.Sinh(catalog, kb, seed), pa, cacK, seed));
        var tb = c.TrungBinh(hatGiong.Length);
        dong[$"{kb}_HR6"] = tb["HR@6"]; dong[$"{kb}_NDCG6"] = tb["NDCG@6"];
    }
    doNhayBanRa.Add(dong);
}
ketQua["doNhayBanRa"] = doNhayBanRa;

// ---------------- 4. Khởi đầu lạnh phía khách: khách chỉ có m hành vi gần nhất ----------------
var paLanh = new[] { PhuongAn.BanChay(), phuongAn[4], phuongAn[5], phuongAn[^1] };
var khachMoi = new List<object>();
foreach (int? m in new int?[] { 0, 1, 2, 3, 5, null })
{
    var dong = new Dictionary<string, object> { ["soHanhVi"] = m?.ToString() ?? "Toàn bộ" };
    foreach (var pa in paLanh)
    {
        var c = new ChiSo();
        foreach (var seed in hatGiong)
        {
            var mp = MoPhong.Sinh(catalog, KichBan.MuaKem, seed);
            if (m.HasValue) mp = mp.CatLichSu(m.Value);
            c.Cong(DanhGia.Chay(mp, pa, cacK, seed));
        }
        dong[pa.Ten] = c.TrungBinh(hatGiong.Length)["HR@6"];
    }
    khachMoi.Add(dong);
}
ketQua["khachMoi"] = khachMoi;

// ---------------- 5. Khởi đầu lạnh phía sản phẩm: 20% sản phẩm chưa có tương tác nào ----------------
var spMoi = new Dictionary<string, object>();
foreach (var pa in paLanh)
{
    var c = new ChiSo();
    int soCa = 0;
    foreach (var seed in hatGiong)
    {
        var mp = MoPhong.Sinh(catalog, KichBan.MuaKem, seed).LamMoiSanPham(0.2, seed);
        soCa += mp.Khach.Count;
        c.Cong(DanhGia.Chay(mp, pa, cacK, seed));
    }
    var tb = c.TrungBinh(hatGiong.Length);
    spMoi[pa.Ten] = new { HR6 = tb["HR@6"], HR10 = tb["HR@10"] };
    spMoi["soCa"] = soCa;
}
ketQua["sanPhamMoi"] = spMoi;

// ---------------- 6. Dữ liệu thật: giữ lại lần mua cuối của mỗi khách ----------------
var that = DanhGia.TrenDuLieuThat(catalog, phuongAn, cacK);
ketQua["duLieuThat"] = that;

var json = JsonSerializer.Serialize(ketQua, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
File.WriteAllText(Path.Combine(thuMucKetQua, "ket-qua-thuc-nghiem.json"), json, new UTF8Encoding(false));
Console.WriteLine(json);

// =====================================================================================

enum KichBan { ChonDeu, UuTienPhoBien, MuaKem }

record ThongKeDuLieu(int SoSanPham, int SoSanPhamDangBan, int SoDanhMuc, int SoDanhMucLaCoSP, int SoDanhMucGoc,
    int SoKhachCoHanhVi, int SoHanhVi, Dictionary<string, int> TheoLoai, int SoDonHang, int SoDonDaGiao, int SoDanhGia, int SoNhatKyGoiY);

class DuLieu
{
    public Dictionary<int, SanPhamGoiY> SanPham = new();
    public Dictionary<int, SanPhamGoiY> DangBan = new();
    public List<(int UserId, HanhViGoiY B)> HanhVi = new();
    public ThongKeDuLieu ThongKe = null!;

    public static async Task<DuLieu> NapAsync(string cs)
    {
        var d = new DuLieu();
        await using var cn = new SqlConnection(cs);
        await cn.OpenAsync();
        var dangBan = new HashSet<int>();
        await using (var cmd = new SqlCommand(@"
            SELECT p.ProductId, p.CategoryId, c.DanhMucChaId, p.TrangThai,
                   ISNULL((SELECT AVG(CAST(r.SoSao AS float)) FROM Reviews r WHERE r.ProductId = p.ProductId), 0),
                   ISNULL((SELECT SUM(od.SoLuong) FROM OrderDetails od JOIN Orders o ON o.OrderId = od.OrderId
                           WHERE od.ProductId = p.ProductId AND o.TrangThai <> 'DaHuy'), 0)
            FROM Products p JOIN Categories c ON c.CategoryId = p.CategoryId", cn))
        await using (var rd = await cmd.ExecuteReaderAsync())
            while (await rd.ReadAsync())
            {
                var sp = new SanPhamGoiY(rd.GetInt32(0), rd.GetInt32(1), rd.IsDBNull(2) ? null : rd.GetInt32(2), rd.GetDouble(4), rd.GetInt32(5));
                d.SanPham[sp.ProductId] = sp;
                if (rd.GetBoolean(3)) d.DangBan[sp.ProductId] = sp;
            }
        await using (var cmd = new SqlCommand("SELECT UserId, ProductId, LoaiHanhVi, GiaTri, ThoiGian FROM UserBehaviors", cn))
        await using (var rd = await cmd.ExecuteReaderAsync())
            while (await rd.ReadAsync())
                d.HanhVi.Add((rd.GetInt32(0), new HanhViGoiY(rd.GetInt32(1), rd.GetString(2), rd.GetDouble(3), rd.GetDateTime(4))));

        async Task<int> Dem(string sql) { await using var c = new SqlCommand(sql, cn); return Convert.ToInt32(await c.ExecuteScalarAsync()); }
        d.ThongKe = new ThongKeDuLieu(
            d.SanPham.Count, d.DangBan.Count,
            await Dem("SELECT COUNT(*) FROM Categories"),
            d.DangBan.Values.Select(p => p.CategoryId).Distinct().Count(),
            await Dem("SELECT COUNT(*) FROM Categories WHERE DanhMucChaId IS NULL"),
            d.HanhVi.Select(h => h.UserId).Distinct().Count(), d.HanhVi.Count,
            d.HanhVi.GroupBy(h => h.B.LoaiHanhVi).ToDictionary(g => g.Key, g => g.Count()),
            await Dem("SELECT COUNT(*) FROM Orders"), await Dem("SELECT COUNT(*) FROM Orders WHERE TrangThai = 'DaGiao'"),
            await Dem("SELECT COUNT(*) FROM Reviews"), await Dem("SELECT COUNT(*) FROM RecommendationLogs"));
        return d;
    }
}

// Một khách trong tập đánh giá: lịch sử đưa vào thuật toán và sản phẩm đáp án (lần mua tiếp theo)
record KhachDanhGia(int UserId, List<HanhViGoiY> LichSu, int DapAn);

class MoPhong
{
    public static readonly DateTime Now = new(2026, 11, 1);
    public List<KhachDanhGia> Khach = new();
    public Dictionary<int, SanPhamGoiY> UngVien = new();
    public Dictionary<int, SanPhamGoiY> TatCa = new();
    // Tương tác dùng để tính ma trận độ tương đồng (không chứa đáp án)
    public List<(int UserId, int ProductId, double GiaTri)> TuongTac = new();

    static readonly (string Loai, double TrongSo, double TyLe)[] LoaiHanhVi =
    {
        (BehaviorType.Xem, 1, 0.55), (BehaviorType.TimKiem, 1, 0.22), (BehaviorType.ThemGioHang, 2, 0.10),
        (BehaviorType.DanhGia, 2, 0.06), (BehaviorType.Mua, 3, 0.07)
    };

    static (string, double) LoaiNgauNhien(Random r)
    {
        var x = r.NextDouble(); double tichLuy = 0;
        foreach (var (l, w, t) in LoaiHanhVi) { tichLuy += t; if (x < tichLuy) return (l, w); }
        return (BehaviorType.Xem, 1);
    }

    public static MoPhong Sinh(DuLieu dl, KichBan kb, int seed, int soKhach = 300)
    {
        var r = new Random(seed * 7919 + (int)kb);
        var mp = new MoPhong { UngVien = dl.DangBan, TatCa = dl.SanPham };
        var theoDm = dl.DangBan.Values.GroupBy(p => p.CategoryId).ToDictionary(g => g.Key, g => g.Select(p => p.ProductId).ToList());
        var dsDm = theoDm.Keys.OrderBy(x => x).ToList();
        var chaCua = dl.DangBan.Values.GroupBy(p => p.CategoryId).ToDictionary(g => g.Key, g => g.First().DanhMucChaId);
        var maxBan = dl.DangBan.Values.Max(p => p.SoLuongDaBan);

        // Quan hệ mua kèm (chỉ dùng ở kịch bản 3): mỗi sản phẩm có 2 sản phẩm bổ trợ thuộc nhóm thiết bị gốc khác,
        // cố định trong một lần chạy (ví dụ máy đo huyết áp đi kèm pin, vòng bít; máy xông đi kèm khẩu trang)
        var boTro = new Dictionary<int, List<int>>();
        foreach (var p in dl.DangBan.Values.OrderBy(p => p.ProductId))
        {
            var khacGoc = dl.DangBan.Values.Where(q => q.DanhMucChaId != p.DanhMucChaId).Select(q => q.ProductId).OrderBy(x => x).ToList();
            boTro[p.ProductId] = Enumerable.Range(0, 2).Select(_ => khacGoc[r.Next(khacGoc.Count)]).Distinct().ToList();
        }

        int ChonTrongDm(int dm, ISet<int> boQua, bool uuTienPhoBien)
        {
            var ds = theoDm[dm].Where(p => !boQua.Contains(p)).ToList();
            if (ds.Count == 0) return -1;
            if (!uuTienPhoBien) return ds[r.Next(ds.Count)];
            var w = ds.Select(p => 1 + 2.0 * dl.DangBan[p].SoLuongDaBan / Math.Max(1, maxBan) + dl.DangBan[p].DiemDanhGiaTB / 5).ToList();
            var x = r.NextDouble() * w.Sum();
            for (int i = 0; i < ds.Count; i++) { x -= w[i]; if (x <= 0) return ds[i]; }
            return ds[^1];
        }

        for (int u = 1; u <= soKhach; u++)
        {
            var ls = new List<HanhViGoiY>();
            var cu = dsDm[r.Next(dsDm.Count)];
            var hienTai = r.NextDouble() < 0.35 ? dsDm.Where(d => d != cu).ElementAt(r.Next(dsDm.Count - 1)) : cu;
            void Them(int dm, int n, double tuNgay, double denNgay)
            {
                for (int i = 0; i < n; i++)
                {
                    var (loai, w) = LoaiNgauNhien(r);
                    var p = theoDm[dm][r.Next(theoDm[dm].Count)];
                    var t = Now.AddDays(-(tuNgay + r.NextDouble() * (denNgay - tuNgay)));
                    ls.Add(new HanhViGoiY(p, loai, w, t));
                    // Kịch bản 3: khách thêm giỏ / mua thì thường xem hoặc mua kèm sản phẩm bổ trợ
                    if (kb == KichBan.MuaKem && (loai == BehaviorType.Mua || loai == BehaviorType.ThemGioHang) && r.NextDouble() < 0.6)
                    {
                        var q = boTro[p][r.Next(boTro[p].Count)];
                        var laMua = r.NextDouble() < 0.5;
                        ls.Add(new HanhViGoiY(q, laMua ? BehaviorType.Mua : BehaviorType.Xem, laMua ? 3 : 1, t.AddHours(r.Next(1, 72))));
                    }
                }
            }
            Them(cu, r.Next(4, 11), 60, 180);
            Them(hienTai, r.Next(2, 6), 0, 20);
            for (int i = 0, n = r.Next(1, 5); i < n; i++) Them(dsDm[r.Next(dsDm.Count)], 1, 0, 180);
            ls = ls.Where(b => b.ThoiGian <= Now).OrderBy(b => b.ThoiGian).ToList();

            // Đáp án: sản phẩm khách mua tiếp theo, chưa từng mua
            var daMua = ls.Where(b => b.LoaiHanhVi == BehaviorType.Mua).Select(b => b.ProductId).ToHashSet();
            int dapAn = -1;
            if (kb == KichBan.MuaKem && r.NextDouble() < 0.5)
            {
                var goc = ls.Where(b => dl.DangBan.ContainsKey(b.ProductId) && dl.DangBan[b.ProductId].CategoryId == hienTai).Select(b => b.ProductId).Distinct().ToList();
                var ungCu = goc.SelectMany(p => boTro[p]).Where(p => !daMua.Contains(p)).Distinct().ToList();
                if (ungCu.Count > 0) dapAn = ungCu[r.Next(ungCu.Count)];
            }
            if (dapAn < 0)
            {
                var dm = hienTai;
                if (r.NextDouble() >= 0.65)
                {
                    var anhEm = dsDm.Where(d => d != hienTai && chaCua[d] == chaCua[hienTai] && chaCua[d] != null).ToList();
                    if (anhEm.Count > 0) dm = anhEm[r.Next(anhEm.Count)];
                }
                dapAn = ChonTrongDm(dm, daMua, kb != KichBan.ChonDeu);
                if (dapAn < 0) dapAn = ChonTrongDm(hienTai, daMua, kb != KichBan.ChonDeu);
            }
            if (dapAn < 0) continue;
            mp.Khach.Add(new KhachDanhGia(u, ls, dapAn));
            mp.TuongTac.AddRange(ls.Select(b => (u, b.ProductId, b.GiaTri)));
        }
        return mp;
    }

    // Chỉ giữ m hành vi gần nhất của mỗi khách (mô phỏng khách mới có ít dữ liệu); ma trận CF giữ nguyên
    public MoPhong CatLichSu(int m) => new()
    {
        UngVien = UngVien, TatCa = TatCa, TuongTac = TuongTac,
        Khach = Khach.Select(k => k with { LichSu = k.LichSu.OrderByDescending(b => b.ThoiGian).Take(m).OrderBy(b => b.ThoiGian).ToList() }).ToList()
    };

    // Chọn ngẫu nhiên một tỷ lệ sản phẩm coi là "mới lên kệ": xoá mọi tương tác với chúng,
    // chỉ đánh giá những khách có đáp án là sản phẩm mới
    public MoPhong LamMoiSanPham(double tyLe, int seed)
    {
        var r = new Random(seed * 104729);
        var moi = UngVien.Keys.OrderBy(_ => r.Next()).Take((int)(UngVien.Count * tyLe)).ToHashSet();
        return new MoPhong
        {
            UngVien = UngVien, TatCa = TatCa,
            TuongTac = TuongTac.Where(t => !moi.Contains(t.ProductId)).ToList(),
            Khach = Khach.Where(k => moi.Contains(k.DapAn))
                .Select(k => k with { LichSu = k.LichSu.Where(b => !moi.Contains(b.ProductId)).ToList() }).ToList()
        };
    }
}

class PhuongAn
{
    public string Ten = "";
    // (lịch sử, ứng viên, tất cả sản phẩm, độ tương đồng, k, bỏ qua, random) -> danh sách đã xếp hạng
    public Func<IReadOnlyCollection<HanhViGoiY>, IReadOnlyDictionary<int, SanPhamGoiY>, IReadOnlyDictionary<int, SanPhamGoiY>,
        IReadOnlyDictionary<int, List<(int, double)>>, int, HashSet<int>, Random, List<int>> XepHang = null!;
    public int SoLangGieng = 30;
    // Thời điểm tính suy giảm (dữ liệu thật đặt bằng mốc của từng ca)
    public static DateTime ThoiDiem = MoPhong.Now;

    // Bù bằng bán chạy giống hệ thống khi danh sách cá nhân chưa đủ K
    static List<int> Bu(List<int> ds, IReadOnlyDictionary<int, SanPhamGoiY> uv, int k, HashSet<int> boQua)
    {
        if (ds.Count < k) ds.AddRange(RecommendationService.XepHangBanChay(uv.Values, k - ds.Count, boQua.Concat(ds).ToHashSet()));
        return ds;
    }

    public static PhuongAn TheoThamSo(string ten, ThamSoGoiY ts) => new()
    {
        Ten = ten, SoLangGieng = ts.SoLangGieng,
        XepHang = (ls, uv, all, sim, k, boQua, _) => ls.Count == 0
            ? RecommendationService.XepHangBanChay(uv.Values, k, boQua)
            : Bu(RecommendationService.XepHang(ls, uv, all, sim, ts, k, boQua, ThoiDiem), uv, k, boQua)
    };

    public static PhuongAn NgauNhien() => new()
    {
        Ten = "Ngẫu nhiên",
        XepHang = (ls, uv, all, sim, k, boQua, r) => uv.Keys.Where(p => !boQua.Contains(p)).OrderBy(_ => r.Next()).Take(k).ToList()
    };

    public static PhuongAn BanChay() => new()
    {
        Ten = "Bán chạy",
        XepHang = (ls, uv, all, sim, k, boQua, _) => RecommendationService.XepHangBanChay(uv.Values, k, boQua)
    };

    // Phiên bản trong bản thảo ban đầu: cộng trọng số theo danh mục lá, không suy giảm, không lan truyền,
    // loại mọi sản phẩm đã tương tác, khách mới nhận sản phẩm có điểm đánh giá cao nhất
    public static PhuongAn BanThao() => new()
    {
        Ten = "Phiên bản bản thảo ban đầu",
        XepHang = (ls, uv, all, sim, k, boQua, _) =>
        {
            var daTuongTac = ls.Select(b => b.ProductId).ToHashSet();
            var qt = ls.Where(b => all.ContainsKey(b.ProductId)).GroupBy(b => all[b.ProductId].CategoryId).ToDictionary(g => g.Key, g => g.Sum(b => b.GiaTri));
            var maxQt = qt.Values.DefaultIfEmpty(0).Max();
            var maxBan = all.Values.Max(p => p.SoLuongDaBan);
            var ds = uv.Values.Where(p => !daTuongTac.Contains(p.ProductId) && qt.ContainsKey(p.CategoryId))
                .OrderByDescending(p => 0.6 * qt[p.CategoryId] / maxQt + 0.25 * p.DiemDanhGiaTB / 5 + 0.15 * (double)p.SoLuongDaBan / Math.Max(1, maxBan))
                .ThenBy(p => p.ProductId).Take(k).Select(p => p.ProductId).ToList();
            if (ds.Count < k)
                ds.AddRange(uv.Values.Where(p => !daTuongTac.Contains(p.ProductId) && !ds.Contains(p.ProductId))
                    .OrderByDescending(p => p.DiemDanhGiaTB).ThenBy(p => p.ProductId).Take(k - ds.Count).Select(p => p.ProductId));
            return ds;
        }
    };
}

class ChiSo
{
    readonly Dictionary<string, double> _tong = new();
    public void Cong(Dictionary<string, double> x) { foreach (var (k, v) in x) _tong[k] = _tong.GetValueOrDefault(k) + v; }
    public Dictionary<string, double> TrungBinh(int n) => _tong.ToDictionary(x => x.Key, x => Math.Round(x.Value / n, 3));
}

static class DanhGia
{
    // HR@K, NDCG@K (một đáp án nên IDCG = 1), Precision@K = HR@K / K, độ phủ@6
    public static Dictionary<string, double> Chay(MoPhong mp, PhuongAn pa, int[] cacK, int seed)
    {
        var r = new Random(seed * 31 + pa.Ten.Length);
        var sim = RecommendationService.TinhDoTuongDong(mp.TuongTac, pa.SoLangGieng);
        int kMax = cacK.Max();
        var hit = cacK.ToDictionary(k => k, _ => 0.0);
        var ndcg = cacK.ToDictionary(k => k, _ => 0.0);
        var phu = new HashSet<int>();
        foreach (var kh in mp.Khach)
        {
            var boQua = kh.LichSu.Where(b => b.LoaiHanhVi == BehaviorType.Mua).Select(b => b.ProductId).ToHashSet();
            var ds = pa.XepHang(kh.LichSu, mp.UngVien, mp.TatCa, sim, kMax, boQua, r);
            foreach (var p in ds.Take(6)) phu.Add(p);
            var viTri = ds.IndexOf(kh.DapAn);
            foreach (var k in cacK)
                if (viTri >= 0 && viTri < k) { hit[k]++; ndcg[k] += 1 / Math.Log2(viTri + 2); }
        }
        var n = Math.Max(1, mp.Khach.Count);
        var kq = new Dictionary<string, double>();
        foreach (var k in cacK)
        {
            kq[$"HR@{k}"] = hit[k] / n;
            kq[$"NDCG@{k}"] = ndcg[k] / n;
            kq[$"P@{k}"] = hit[k] / n / k;
        }
        kq["DoPhu@6"] = (double)phu.Count / mp.UngVien.Count;
        return kq;
    }

    // Dữ liệu thật: với mỗi khách có hành vi trước lần mua cuối, giữ lại lần mua cuối làm đáp án
    public static object TrenDuLieuThat(DuLieu dl, List<PhuongAn> dsPa, int[] cacK)
    {
        var theoKhach = dl.HanhVi.GroupBy(h => h.UserId).ToList();
        var cacCa = new List<(int UserId, List<HanhViGoiY> LichSu, int DapAn, DateTime Moc)>();
        foreach (var g in theoKhach)
        {
            var mua = g.Where(h => h.B.LoaiHanhVi == BehaviorType.Mua && dl.DangBan.ContainsKey(h.B.ProductId)).OrderBy(h => h.B.ThoiGian).ToList();
            if (mua.Count == 0) continue;
            var cuoi = mua[^1].B;
            // Đơn cuối có thể gồm nhiều sản phẩm cùng lúc: lịch sử chỉ lấy hành vi trước thời điểm đặt đơn đó 1 phút
            var moc = cuoi.ThoiGian.AddMinutes(-1);
            var ls = g.Select(h => h.B).Where(b => b.ThoiGian < moc).OrderBy(b => b.ThoiGian).ToList();
            if (ls.Count == 0) continue;
            var daMua = ls.Where(b => b.LoaiHanhVi == BehaviorType.Mua).Select(b => b.ProductId).ToHashSet();
            if (daMua.Contains(cuoi.ProductId)) continue;
            cacCa.Add((g.Key, ls, cuoi.ProductId, moc));
        }
        var kq = new Dictionary<string, object> { ["soCa"] = cacCa.Count };
        foreach (var pa in dsPa)
        {
            var hit = cacK.ToDictionary(k => k, _ => 0);
            foreach (var ca in cacCa)
            {
                // Ma trận CF chỉ dùng hành vi xảy ra trước mốc của ca đang thử (không nhìn trước tương lai)
                var tt = dl.HanhVi.Where(h => h.B.ThoiGian < ca.Moc).Select(h => (h.UserId, h.B.ProductId, h.B.GiaTri));
                var sim = RecommendationService.TinhDoTuongDong(tt, pa.SoLangGieng);
                var boQua = ca.LichSu.Where(b => b.LoaiHanhVi == BehaviorType.Mua).Select(b => b.ProductId).ToHashSet();
                PhuongAn.ThoiDiem = ca.Moc;
                var ds = pa.XepHang(ca.LichSu, dl.DangBan, dl.SanPham, sim, cacK.Max(), boQua, new Random(ca.UserId));
                var viTri = ds.IndexOf(ca.DapAn);
                foreach (var k in cacK) if (viTri >= 0 && viTri < k) hit[k]++;
            }
            kq[pa.Ten] = cacK.ToDictionary(k => $"HR@{k}", k => cacCa.Count == 0 ? 0 : Math.Round((double)hit[k] / cacCa.Count, 3));
        }
        return kq;
    }
}
