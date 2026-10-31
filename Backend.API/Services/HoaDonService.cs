using System.Text.RegularExpressions;
using Backend.API.Models;
namespace Backend.API.Services;

// Hoá đơn GTGT (bản thể hiện) theo Nghị định 254/2026/NĐ-CP: giá bán trên web đã gồm thuế,
// hoá đơn tách lại tiền chưa thuế / tiền thuế theo từng thuế suất.
public static class HoaDonService
{
    // shortcut: mọi sản phẩm cùng 5% (thiết bị, dụng cụ y tế), phí giao hàng là dịch vụ 10% đang giảm còn 8%
    // đến 31/12/2026 (NQ 204/2025/QH15); thêm cột thuế suất cho sản phẩm khi bán mặt hàng khác mức.
    public const int ThueSuatHangHoa = 5;
    public const int ThueSuatVanChuyen = 8;
    public const string LoaiDoanhNghiep = "DoanhNghiep", LoaiHoKinhDoanh = "HoKinhDoanh", LoaiCaNhan = "CaNhan";

    // ===== Mã số thuế người mua =====
    // Doanh nghiệp / tổ chức: 10 số (chữ số cuối là chữ số kiểm tra) hoặc 13 số cho chi nhánh / đơn vị phụ thuộc (10 số + 3 số).
    // Hộ kinh doanh: MST 10/13 số đã được cấp, hoặc số định danh cá nhân 12 số của chủ hộ (dùng thay MST, TT 86/2024/TT-BTC).
    // Cá nhân: chỉ nhận số định danh cá nhân 12 số, 3 số đầu là mã tỉnh 001-096.
    // Trả về mã đã chuẩn hoá, hoặc null nếu sai.
    public static string? ChuanHoaMaSoThue(string? ma, string loai)
    {
        var so = Regex.Replace(ma ?? "", @"[\s.\-]", "");
        if (!Regex.IsMatch(so, @"^\d+$")) return null;
        if (so.Length == 12 && loai is LoaiCaNhan or LoaiHoKinhDoanh)
            return int.Parse(so[..3]) is >= 1 and <= 96 ? so : null;
        if (loai == LoaiCaNhan || so.Length is not (10 or 13) || !ChuSoKiemTraDung(so[..10])) return null;
        if (so.Length == 13 && so[10..] == "000") return null;
        return so.Length == 10 ? so : $"{so[..10]}-{so[10..]}";
    }

    // Email nhận hoá đơn (không bắt buộc): một @, có tên miền, tối đa 254 ký tự
    public static bool EmailHopLe(string email) =>
        email.Length <= 254 && Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$");

    private static bool ChuSoKiemTraDung(string ma10)
    {
        int[] trongSo = { 31, 29, 23, 19, 17, 13, 7, 5, 3 };
        var du = trongSo.Select((w, i) => w * (ma10[i] - '0')).Sum() % 11;
        return du != 0 && 10 - du == ma10[9] - '0';
    }

    // ===== Số tiền bằng chữ =====
    private static readonly string[] ChuSo = { "không", "một", "hai", "ba", "bốn", "năm", "sáu", "bảy", "tám", "chín" };
    private static readonly string[] DonVi = { "", " nghìn", " triệu", " tỷ", " nghìn tỷ", " triệu tỷ" };

    public static string DocSoTien(decimal soTien)
    {
        var n = (long)Math.Round(Math.Abs(soTien), MidpointRounding.AwayFromZero);
        if (n == 0) return "Không đồng";
        var nhom = new List<int>();
        for (; n > 0; n /= 1000) nhom.Add((int)(n % 1000));
        var phan = new List<string>();
        for (int i = nhom.Count - 1; i >= 0; i--)
            if (nhom[i] > 0) phan.Add(DocBaSo(nhom[i], dayDu: i < nhom.Count - 1) + DonVi[i]);
        var s = string.Join(" ", phan) + " đồng";
        return char.ToUpper(s[0]) + s[1..];
    }

    // dayDu: nhóm không đứng đầu phải đọc đủ "không trăm", "lẻ" (1.000.005 = một triệu không trăm lẻ năm)
    private static string DocBaSo(int n, bool dayDu)
    {
        int tram = n / 100, chuc = n / 10 % 10, dv = n % 10;
        var p = new List<string>();
        if (dayDu || tram > 0) { p.Add(ChuSo[tram]); p.Add("trăm"); }
        if (chuc == 0) { if (dv > 0 && (dayDu || tram > 0)) p.Add("lẻ"); }
        else if (chuc == 1) p.Add("mười");
        else { p.Add(ChuSo[chuc]); p.Add("mươi"); }
        if (dv > 0)
            p.Add(dv == 1 && chuc > 1 ? "mốt" : dv == 5 && chuc > 0 ? "lăm" : dv == 4 && chuc > 1 ? "tư" : ChuSo[dv]);
        return string.Join(" ", p);
    }

    // ===== Lập nội dung hoá đơn từ đơn hàng =====
    public record Dong(int Stt, string TenHang, string DonViTinh, int? SoLuong, decimal? DonGia, decimal ThanhTien, int ThueSuat);
    public record TongTheoThue(int ThueSuat, decimal TienChuaThue, decimal TienThue);

    private static decimal ChuaThue(decimal giaGomThue, int thueSuat) =>
        Math.Round(giaGomThue * 100 / (100 + thueSuat), 0, MidpointRounding.AwayFromZero);

    public static (List<Dong> Dong, List<TongTheoThue> TheoThue) TinhDong(Order o)
    {
        var dong = new List<Dong>();
        var gomThue = new Dictionary<int, decimal>();
        void Them(string ten, string dvt, int? sl, decimal? donGiaGomThue, decimal thanhTienGomThue, int ts)
        {
            dong.Add(new Dong(dong.Count + 1, ten, dvt, sl, donGiaGomThue is decimal g ? ChuaThue(g, ts) : null, ChuaThue(thanhTienGomThue, ts), ts));
            gomThue[ts] = gomThue.GetValueOrDefault(ts) + thanhTienGomThue;
        }
        // shortcut: đơn vị tính luôn "Cái", thêm cột đơn vị tính cho sản phẩm khi cần (hộp, cặp...)
        foreach (var d in o.OrderDetails)
            Them(d.Product?.TenSP ?? $"Sản phẩm #{d.ProductId}", "Cái", d.SoLuong, d.DonGia, d.SoLuong * d.DonGia, ThueSuatHangHoa);
        if (o.SoTienGiam > 0)
            Them($"Chiết khấu thương mại{(o.Promotion != null ? $" ({o.Promotion.TenKM})" : "")}", "", null, null, -o.SoTienGiam, ThueSuatHangHoa);
        var phiShip = o.TongTien + o.SoTienGiam - o.OrderDetails.Sum(d => d.SoLuong * d.DonGia);
        if (phiShip > 0) Them("Phí vận chuyển", "Lần", 1, phiShip, phiShip, ThueSuatVanChuyen);

        // Tiền thuế = phần gồm thuế - phần chưa thuế, để tổng hoá đơn luôn khớp đúng số tiền khách đã trả
        var theoThue = gomThue.OrderBy(x => x.Key).Select(x =>
        {
            var chuaThue = dong.Where(l => l.ThueSuat == x.Key).Sum(l => l.ThanhTien);
            return new TongTheoThue(x.Key, chuaThue, x.Value - chuaThue);
        }).ToList();
        return (dong, theoThue);
    }
}
