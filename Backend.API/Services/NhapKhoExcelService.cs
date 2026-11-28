using System.Globalization;
using System.Text;
using Backend.API.Controllers;
using Backend.API.Data;
using Backend.API.Models;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Services;

// Nhập tồn kho (kèm sản phẩm / danh mục mới) cho một chi nhánh từ file Excel.
// Luồng: đọc file -> kiểm tra từng dòng (không ghi gì) -> nếu không có lỗi và không phải xem trước thì ghi trong 1 transaction.
// Sản phẩm đã có: chỉ cập nhật tồn kho của chi nhánh, KHÔNG đổi tên/giá (giá dùng chung toàn hệ thống).
public class NhapKhoExcelService
{
    public const string DatLai = "DatLai";     // số lượng trong file là tồn kho mới
    public const string CongThem = "CongThem"; // số lượng trong file được cộng thêm (nhập lô hàng mới)
    public const int SoDongToiDa = 5000;

    private static readonly string[] TieuDe = { "Mã SP", "Tên sản phẩm", "Danh mục", "Nhà cung cấp", "Giá", "Số lượng", "Mức tối thiểu" };

    private readonly AppDbContext _db;
    public NhapKhoExcelService(AppDbContext db) => _db = db;

    public class DongNhap
    {
        public int Dong { get; set; }
        public string? MaSP { get; set; }
        public string? TenSP { get; set; }
        public string? DanhMuc { get; set; }
        public string? NhaCungCap { get; set; }
        public decimal? Gia { get; set; }
        public int? SoLuong { get; set; }
        public int? MucToiThieu { get; set; }
        // Kết quả kiểm tra
        public string KetQua { get; set; } = "";
        public int? SoLuongCu { get; set; }
        public int? SoLuongMoi { get; set; }
        public List<string> Loi { get; } = new();
        public List<string> GhiChu { get; } = new();
        internal int? ProductId;
        internal Product? SanPhamMoi;
    }

    public class KetQuaNhap
    {
        public bool DaLuu { get; set; }
        public string? LoiChung { get; set; }
        public string CheDo { get; set; } = DatLai;
        public string TenChiNhanh { get; set; } = "";
        public bool KichHoatChiNhanh { get; set; }
        public int TongDong { get; set; }
        public int SoLoi { get; set; }
        public int SoBoQua { get; set; }
        public int SoCapNhat { get; set; }
        public int SoSanPhamMoi { get; set; }
        public int SoDanhMucMoi { get; set; }
        public int SoNhaCungCapMoi { get; set; }
        public List<DongNhap> Dong { get; set; } = new();
    }

    // ===================== Đọc file =====================

    // "Số lượng" -> "soluong": bỏ dấu, khoảng trắng để khớp tiêu đề cột linh hoạt
    private static string ChuanHoa(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s.Trim().ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(ch)) sb.Append(ch);
        return sb.ToString();
    }

    private static string? CotTheoTieuDe(string tieuDe) => ChuanHoa(tieuDe) switch
    {
        "masp" or "masanpham" or "ma" or "sku" => "MaSP",
        "tensanpham" or "tensp" or "ten" => "TenSP",
        "danhmuc" => "DanhMuc",
        "nhacungcap" or "ncc" => "NhaCungCap",
        "gia" or "giaban" or "dongia" => "Gia",
        "soluong" or "soluongton" or "tonkho" => "SoLuong",
        "muctoithieu" or "toithieu" or "soluongtoithieu" => "MucToiThieu",
        _ => null
    };

    private static string? DocChu(IXLCell c)
    {
        if (c.Value.IsBlank) return null;
        var s = c.Value.IsNumber ? c.Value.GetNumber().ToString(CultureInfo.InvariantCulture) : c.GetFormattedString();
        s = s.Trim();
        return s.Length == 0 ? null : s;
    }

    // Số có thể được gõ dạng chữ "1.250.000 đ" -> bỏ ký tự phân cách
    private static bool DocSo(IXLCell c, out decimal so, out bool trong)
    {
        so = 0; trong = c.Value.IsBlank;
        if (trong) return true;
        if (c.Value.IsNumber) { so = (decimal)c.Value.GetNumber(); return true; }
        var s = new string(c.GetFormattedString().Where(ch => char.IsDigit(ch) || ch == '-').ToArray());
        if (s.Length == 0) { trong = string.IsNullOrWhiteSpace(c.GetFormattedString()); return trong; }
        return decimal.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out so);
    }

    private static (List<DongNhap> Dong, string? Loi) DocFile(Stream file)
    {
        XLWorkbook wb;
        try { wb = new XLWorkbook(file); }
        catch { return (new(), "Không đọc được file. Hãy dùng file .xlsx (Excel 2007 trở lên), có thể tải file mẫu để điền."); }
        using (wb)
        {
            var ws = wb.Worksheets.FirstOrDefault(w => ChuanHoa(w.Name) == "tonkho") ?? wb.Worksheets.First();
            var dungVung = ws.RangeUsed();
            if (dungVung == null) return (new(), "File không có dữ liệu.");

            // Dòng tiêu đề: một trong 10 dòng đầu có cột "Số lượng"
            IXLRow? dongTieuDe = null;
            var cot = new Dictionary<string, int>();
            foreach (var row in ws.RowsUsed().Take(10))
            {
                var tam = new Dictionary<string, int>();
                foreach (var c in row.CellsUsed())
                    if (CotTheoTieuDe(c.GetFormattedString()) is string ten && !tam.ContainsKey(ten)) tam[ten] = c.Address.ColumnNumber;
                if (tam.ContainsKey("SoLuong")) { dongTieuDe = row; cot = tam; break; }
            }
            if (dongTieuDe == null)
                return (new(), "Không tìm thấy dòng tiêu đề có cột \"Số lượng\". Các cột cần có: " + string.Join(", ", TieuDe) + ".");
            if (!cot.ContainsKey("MaSP") && !cot.ContainsKey("TenSP"))
                return (new(), "File cần có cột \"Mã SP\" hoặc \"Tên sản phẩm\" để xác định sản phẩm.");

            var ds = new List<DongNhap>();
            var cuoi = dungVung.LastRow().RowNumber();
            for (int r = dongTieuDe.RowNumber() + 1; r <= cuoi; r++)
            {
                IXLCell O(string ten) => ws.Cell(r, cot.TryGetValue(ten, out var so) ? so : 16384);
                var d = new DongNhap
                {
                    Dong = r,
                    MaSP = DocChu(O("MaSP")),
                    TenSP = DocChu(O("TenSP")),
                    DanhMuc = DocChu(O("DanhMuc")),
                    NhaCungCap = DocChu(O("NhaCungCap"))
                };
                if (!DocSo(O("Gia"), out var gia, out var giaTrong)) d.Loi.Add("Giá không phải là số");
                else if (!giaTrong) d.Gia = gia;
                if (!DocSo(O("SoLuong"), out var sl, out var slTrong) || sl != decimal.Truncate(sl) || Math.Abs(sl) > 1_000_000)
                    d.Loi.Add("Số lượng phải là số nguyên");
                else if (!slTrong) d.SoLuong = (int)sl;
                if (!DocSo(O("MucToiThieu"), out var tt, out var ttTrong) || Math.Abs(tt) > 1_000_000) d.Loi.Add("Mức tối thiểu không phải là số hợp lệ");
                else if (!ttTrong) d.MucToiThieu = (int)tt;

                // Bỏ dòng trống hoàn toàn
                if (d.MaSP == null && d.TenSP == null && d.DanhMuc == null && d.Gia == null && d.SoLuong == null && d.Loi.Count == 0) continue;
                ds.Add(d);
                if (ds.Count > SoDongToiDa) return (new(), $"File có quá {SoDongToiDa} dòng, hãy chia nhỏ để nhập.");
            }
            if (ds.Count == 0) return (new(), "File không có dòng dữ liệu nào bên dưới tiêu đề.");
            return (ds, null);
        }
    }

    // ===================== Kiểm tra + ghi =====================

    public async Task<KetQuaNhap> NhapAsync(Stream file, string tenFile, ChiNhanh chiNhanh, string cheDo, bool xemTruoc, int nguoiNhapId)
    {
        var kq = new KetQuaNhap { CheDo = cheDo, TenChiNhanh = chiNhanh.TenChiNhanh };
        var (dong, loiFile) = DocFile(file);
        if (loiFile != null) { kq.LoiChung = loiFile; return kq; }
        kq.Dong = dong;
        kq.TongDong = dong.Count;

        var sanPham = await _db.Products.AsNoTracking().Select(p => new { p.ProductId, p.MaSP, p.TenSP, p.Gia }).ToListAsync();
        var danhMuc = await _db.Categories.AsNoTracking().ToListAsync();
        var nhaCungCap = await _db.Suppliers.AsNoTracking().ToListAsync();
        var tonKho = await _db.Inventories.Where(i => i.ChiNhanhId == chiNhanh.ChiNhanhId).ToDictionaryAsync(i => i.ProductId);

        var danhMucMoi = new List<Category>();
        var nccMoi = new List<Supplier>();
        var daGap = new Dictionary<string, int>(); // khoá sản phẩm -> dòng đầu tiên, để báo trùng
        Supplier? nccMacDinh = nhaCungCap.OrderBy(n => n.SupplierId).FirstOrDefault();

        foreach (var d in dong)
        {
            if (d.Loi.Count > 0) { d.KetQua = "Lỗi"; continue; }
            if (d.SoLuong == null)
            {
                d.KetQua = "Bỏ qua";
                d.GhiChu.Add("Không điền số lượng nên không nhập dòng này");
                continue;
            }
            if (d.SoLuong < 0) d.Loi.Add("Số lượng không được âm");
            if (d.MucToiThieu < 0) d.Loi.Add("Mức tối thiểu không được âm");

            // Tìm sản phẩm: ưu tiên mã, không có mã thì theo tên
            var timThay = d.MaSP != null
                ? sanPham.Where(p => string.Equals(p.MaSP, d.MaSP, StringComparison.OrdinalIgnoreCase)).ToList()
                : sanPham.Where(p => string.Equals(p.TenSP.Trim(), d.TenSP, StringComparison.OrdinalIgnoreCase)).ToList();
            if (timThay.Count > 1) d.Loi.Add("Có nhiều sản phẩm trùng tên này, hãy ghi Mã SP");

            string khoa;
            if (timThay.Count == 1)
            {
                var sp = timThay[0];
                d.ProductId = sp.ProductId;
                d.MaSP ??= sp.MaSP;
                khoa = "id:" + sp.ProductId;
                if (d.TenSP != null && !string.Equals(d.TenSP, sp.TenSP.Trim(), StringComparison.OrdinalIgnoreCase))
                    d.GhiChu.Add($"Tên trong file khác tên hiện tại \"{sp.TenSP}\", giữ tên hiện tại");
                if (d.Gia != null && d.Gia != sp.Gia)
                    d.GhiChu.Add($"Giá trong file khác giá hiện tại {sp.Gia:N0} đ, giữ giá hiện tại (sửa giá ở trang Sản phẩm)");
                d.TenSP = sp.TenSP;
            }
            else if (timThay.Count == 0)
            {
                // Sản phẩm mới: cần tên, giá, danh mục
                if (d.TenSP == null) d.Loi.Add(d.MaSP != null ? $"Không có sản phẩm mã {d.MaSP}; muốn tạo mới thì điền Tên sản phẩm" : "Thiếu tên sản phẩm");
                else if (d.TenSP.Length > 200) d.Loi.Add("Tên sản phẩm quá 200 ký tự");
                else if (d.MaSP != null && sanPham.Any(p => string.Equals(p.TenSP.Trim(), d.TenSP, StringComparison.OrdinalIgnoreCase)))
                    d.Loi.Add($"Đã có sản phẩm tên \"{d.TenSP}\" với mã khác, kiểm tra lại Mã SP");
                if (d.MaSP != null && d.MaSP.Length > 50) d.Loi.Add("Mã SP quá 50 ký tự");
                if (d.Gia == null || d.Gia <= 0) d.Loi.Add("Sản phẩm mới cần giá lớn hơn 0");
                Category? cat = null;
                if (d.DanhMuc == null) d.Loi.Add("Sản phẩm mới cần danh mục");
                else
                {
                    cat = TimDanhMuc(d.DanhMuc, danhMuc, danhMucMoi, out var loiDm);
                    if (loiDm != null) d.Loi.Add(loiDm);
                    else if (cat != null && cat.CategoryId != 0 && danhMuc.Any(c => c.DanhMucChaId == cat.CategoryId))
                        d.Loi.Add($"\"{cat.TenDanhMuc}\" có danh mục con, hãy ghi dạng \"{cat.TenDanhMuc} > Tên danh mục con\"");
                }
                khoa = "moi:" + (d.MaSP ?? d.TenSP ?? "").ToLowerInvariant();

                if (d.Loi.Count == 0)
                {
                    Supplier ncc;
                    if (d.NhaCungCap != null)
                    {
                        ncc = nhaCungCap.Concat(nccMoi).FirstOrDefault(n => string.Equals(n.TenNCC.Trim(), d.NhaCungCap, StringComparison.OrdinalIgnoreCase))
                            ?? Them(nccMoi, new Supplier { TenNCC = d.NhaCungCap });
                    }
                    else
                    {
                        nccMacDinh ??= Them(nccMoi, new Supplier { TenNCC = "Chưa xác định" });
                        ncc = nccMacDinh;
                        d.GhiChu.Add($"Không ghi nhà cung cấp, tạm gán \"{ncc.TenNCC}\"");
                    }
                    d.SanPhamMoi = new Product
                    {
                        MaSP = d.MaSP,
                        TenSP = d.TenSP!,
                        Gia = d.Gia!.Value,
                        TrangThai = true,
                        // Danh mục / NCC đã có thì gán khoá, mới tạo thì gán đối tượng để EF thêm cùng lúc
                        CategoryId = cat!.CategoryId,
                        Category = cat.CategoryId == 0 ? cat : null!,
                        SupplierId = ncc.SupplierId,
                        Supplier = ncc.SupplierId == 0 ? ncc : null!
                    };
                }
            }
            else khoa = "";

            if (khoa != "" && daGap.TryGetValue(khoa, out var dongTruoc)) d.Loi.Add($"Trùng sản phẩm với dòng {dongTruoc}");
            else if (khoa != "") daGap[khoa] = d.Dong;

            if (d.Loi.Count > 0) { d.KetQua = "Lỗi"; d.SanPhamMoi = null; continue; }

            tonKho.TryGetValue(d.ProductId ?? -1, out var inv);
            d.SoLuongCu = inv?.SoLuongTon;
            d.SoLuongMoi = cheDo == CongThem ? (inv?.SoLuongTon ?? 0) + d.SoLuong : d.SoLuong;
            d.KetQua = d.SanPhamMoi != null ? "Sản phẩm mới" : inv != null ? "Cập nhật tồn" : "Thêm vào chi nhánh";
        }

        // Danh mục / NCC mới chỉ tính những cái thực sự được dùng bởi dòng hợp lệ
        var dongHopLe = dong.Where(d => d.KetQua is "Sản phẩm mới" or "Cập nhật tồn" or "Thêm vào chi nhánh").ToList();
        var catDung = dongHopLe.Where(d => d.SanPhamMoi != null).Select(d => d.SanPhamMoi!.Category).Where(c => c != null).ToList();
        var catMoiDung = danhMucMoi.Where(c => catDung.Contains(c) || catDung.Any(x => x!.DanhMucCha == c)).ToList();
        var nccMoiDung = nccMoi.Where(n => dongHopLe.Any(d => d.SanPhamMoi?.Supplier == n)).ToList();

        kq.SoLoi = dong.Count(d => d.KetQua == "Lỗi");
        kq.SoBoQua = dong.Count(d => d.KetQua == "Bỏ qua");
        kq.SoSanPhamMoi = dongHopLe.Count(d => d.SanPhamMoi != null);
        kq.SoCapNhat = dongHopLe.Count - kq.SoSanPhamMoi;
        kq.SoDanhMucMoi = catMoiDung.Count;
        kq.SoNhaCungCapMoi = nccMoiDung.Count;
        kq.KichHoatChiNhanh = chiNhanh.TrangThai == TrangThaiChiNhanh.ChuaSanSang;
        if (dongHopLe.Count == 0 && kq.SoLoi == 0) kq.LoiChung = "File không có dòng nào điền số lượng để nhập.";
        if (xemTruoc || kq.SoLoi > 0 || dongHopLe.Count == 0) return kq;

        // ===== Ghi dữ liệu =====
        await using var tx = await _db.Database.BeginTransactionAsync();
        var spMoi = dongHopLe.Where(d => d.SanPhamMoi != null).Select(d => d.SanPhamMoi!).ToList();
        _db.Products.AddRange(spMoi); // danh mục / NCC mới được thêm theo
        await _db.SaveChangesAsync();
        var maDaDung = new HashSet<string>(await _db.Products.Where(p => p.MaSP != null).Select(p => p.MaSP!).ToListAsync(), StringComparer.OrdinalIgnoreCase);
        foreach (var p in spMoi.Where(p => p.MaSP == null))
        {
            var ma = ProductsController.MaSPMacDinh(p.ProductId);
            p.MaSP = maDaDung.Contains(ma) ? $"{ma}-{p.ProductId}" : ma;
        }

        foreach (var d in dongHopLe)
        {
            var productId = d.ProductId ?? d.SanPhamMoi!.ProductId;
            if (tonKho.TryGetValue(productId, out var inv))
            {
                inv.SoLuongTon = d.SoLuongMoi!.Value;
                if (d.MucToiThieu.HasValue) inv.SoLuongToiThieu = d.MucToiThieu.Value;
                inv.NgayCapNhat = DateTime.Now;
            }
            else
            {
                inv = new Inventory { ProductId = productId, ChiNhanhId = chiNhanh.ChiNhanhId, SoLuongTon = d.SoLuongMoi!.Value, SoLuongToiThieu = d.MucToiThieu ?? 5 };
                _db.Inventories.Add(inv);
                tonKho[productId] = inv;
            }
        }

        // Lần nhập đầu tiên thành công -> chi nhánh sẵn sàng bán
        var cn = await _db.ChiNhanhs.FirstAsync(c => c.ChiNhanhId == chiNhanh.ChiNhanhId);
        if (cn.TrangThai == TrangThaiChiNhanh.ChuaSanSang) cn.TrangThai = TrangThaiChiNhanh.HoatDong;
        _db.LichSuNhapKhos.Add(new LichSuNhapKho
        {
            ChiNhanhId = cn.ChiNhanhId,
            NguoiNhapId = nguoiNhapId,
            TenFile = tenFile.Length > 260 ? tenFile[..260] : tenFile,
            CheDo = cheDo,
            SoDongTonKho = dongHopLe.Count,
            SoSanPhamMoi = kq.SoSanPhamMoi,
            SoDanhMucMoi = kq.SoDanhMucMoi
        });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        kq.DaLuu = true;
        return kq;
    }

    private static T Them<T>(List<T> ds, T x) { ds.Add(x); return x; }

    // "Máy đo huyết áp" hoặc "Thiết bị chẩn đoán > Máy đo huyết áp". Chưa có thì tạo mới (chưa ghi DB).
    private static Category? TimDanhMuc(string duongDan, List<Category> coSan, List<Category> moi, out string? loi)
    {
        loi = null;
        var phan = duongDan.Split('>').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        bool Trung(Category c, string ten) => string.Equals(c.TenDanhMuc.Trim(), ten, StringComparison.OrdinalIgnoreCase);
        var tatCa = coSan.Concat(moi).ToList();
        if (phan.Count == 0 || phan.Count > 2) { loi = "Danh mục ghi dạng \"Tên\" hoặc \"Danh mục cha > Danh mục con\""; return null; }
        if (phan.Any(p => p.Length > 100)) { loi = "Tên danh mục quá dài"; return null; }

        if (phan.Count == 1)
        {
            var ung = tatCa.Where(c => Trung(c, phan[0])).ToList();
            if (ung.Count > 1) { loi = $"Danh mục \"{phan[0]}\" có ở nhiều nhóm, hãy ghi dạng \"Danh mục cha > {phan[0]}\""; return null; }
            return ung.FirstOrDefault() ?? Them(moi, new Category { TenDanhMuc = phan[0] });
        }

        var cha = tatCa.FirstOrDefault(c => c.DanhMucChaId == null && c.DanhMucCha == null && Trung(c, phan[0]))
            ?? Them(moi, new Category { TenDanhMuc = phan[0] });
        var con = tatCa.FirstOrDefault(c => Trung(c, phan[1])
            && (cha.CategoryId != 0 ? c.DanhMucChaId == cha.CategoryId : c.DanhMucCha == cha));
        if (con != null) return con;
        con = new Category { TenDanhMuc = phan[1] };
        if (cha.CategoryId != 0) con.DanhMucChaId = cha.CategoryId; else con.DanhMucCha = cha;
        return Them(moi, con);
    }

    // ===================== File mẫu =====================

    public async Task<byte[]> TaoFileMauAsync(int? chiNhanhId)
    {
        var danhMuc = await _db.Categories.AsNoTracking().ToDictionaryAsync(c => c.CategoryId);
        string DuongDan(int id) => danhMuc.TryGetValue(id, out var c)
            ? (c.DanhMucChaId is int cha && danhMuc.TryGetValue(cha, out var p) ? $"{p.TenDanhMuc} > {c.TenDanhMuc}" : c.TenDanhMuc)
            : "";
        var sanPham = await _db.Products.AsNoTracking().Where(p => p.TrangThai)
            .OrderBy(p => p.CategoryId).ThenBy(p => p.TenSP)
            .Select(p => new
            {
                p.MaSP, p.TenSP, p.CategoryId, p.Supplier.TenNCC, p.Gia,
                Ton = p.Inventories.Where(i => i.ChiNhanhId == chiNhanhId).Select(i => (int?)i.SoLuongTon).FirstOrDefault(),
                ToiThieu = p.Inventories.Where(i => i.ChiNhanhId == chiNhanhId).Select(i => (int?)i.SoLuongToiThieu).FirstOrDefault()
            }).ToListAsync();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("TonKho");
        for (int i = 0; i < TieuDe.Length; i++) ws.Cell(1, i + 1).Value = TieuDe[i];
        var head = ws.Range(1, 1, 1, TieuDe.Length);
        head.Style.Font.Bold = true;
        head.Style.Font.FontColor = XLColor.White;
        head.Style.Fill.BackgroundColor = XLColor.FromHtml("#0E5E6F");
        int r = 2;
        foreach (var p in sanPham)
        {
            ws.Cell(r, 1).Value = p.MaSP;
            ws.Cell(r, 2).Value = p.TenSP;
            ws.Cell(r, 3).Value = DuongDan(p.CategoryId);
            ws.Cell(r, 4).Value = p.TenNCC;
            ws.Cell(r, 5).Value = p.Gia;
            if (p.Ton.HasValue) ws.Cell(r, 6).Value = p.Ton.Value;
            if (p.ToiThieu.HasValue) ws.Cell(r, 7).Value = p.ToiThieu.Value;
            r++;
        }
        ws.Column(5).Style.NumberFormat.Format = "#,##0";
        ws.Range(2, 6, Math.Max(r, 50), 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF8E1"); // cột cần điền
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
        ws.Column(2).Width = Math.Min(ws.Column(2).Width, 60);

        var hd = wb.Worksheets.Add("HuongDan");
        var dongHd = new[]
        {
            "HƯỚNG DẪN NHẬP TỒN KHO CHO CHI NHÁNH",
            "",
            "1. Sheet TonKho đã liệt kê sẵn sản phẩm đang bán. Chỉ cần điền cột \"Số lượng\" (và \"Mức tối thiểu\" nếu muốn).",
            "2. Dòng để trống \"Số lượng\" sẽ được bỏ qua (chi nhánh không kinh doanh sản phẩm đó).",
            "3. Sản phẩm đã có: chỉ cập nhật tồn kho của chi nhánh, tên và giá giữ nguyên (giá dùng chung toàn hệ thống).",
            "4. Thêm sản phẩm mới: thêm dòng, để trống Mã SP (hệ thống tự sinh) hoặc tự đặt mã; bắt buộc có Tên, Giá, Danh mục.",
            "5. Danh mục ghi \"Tên danh mục\" hoặc \"Danh mục cha > Danh mục con\". Danh mục chưa có sẽ được tạo mới.",
            "6. Nhà cung cấp chưa có sẽ được tạo mới theo tên; để trống thì tạm gán nhà cung cấp đầu tiên.",
            "7. Chế độ \"Đặt lại\": số lượng trong file là tồn kho mới. Chế độ \"Cộng thêm\": cộng vào tồn kho hiện có (nhập lô hàng).",
            "8. Hệ thống cho xem trước kết quả; nếu còn dòng lỗi thì không ghi gì cả, sửa file rồi tải lại."
        };
        for (int i = 0; i < dongHd.Length; i++) hd.Cell(i + 1, 1).Value = dongHd[i];
        hd.Cell(1, 1).Style.Font.Bold = true;
        hd.Column(1).Width = 110;

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
