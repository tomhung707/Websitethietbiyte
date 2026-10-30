using Backend.API.Data;
using Backend.API.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.API.Services;

// Tính danh sách việc "Cần chăm sóc" sau mua cho nhân viên CSKH
public class CareService
{
    // Ngưỡng gom một chỗ để dễ chỉnh
    public const int DanhGiaTuNgay = 3;
    public const int DanhGiaDenNgay = 30;
    public const int BaoHanhConDuoiNgay = 30;
    public const int MuaLaiSauNgay = 30;
    public const int MuaLaiToiDaNgay = 180;
    public const string TenDanhMucVatTu = "Vật tư tiêu hao";

    private readonly AppDbContext _db;
    public CareService(AppDbContext db) => _db = db;

    public class CareTask
    {
        public string Loai { get; set; } = null!;
        public int ThamChieuId { get; set; }
        public int UserId { get; set; }
        public string HoTen { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string? SDT { get; set; }
        public string TieuDe { get; set; } = null!;
        public string MoTa { get; set; } = null!;
        public DateTime NgayMoc { get; set; }
        public int SoNgay { get; set; }
        public int? OrderId { get; set; }
        public int? ProductId { get; set; }
    }

    // chiNhanhId: nhân viên đã gán chi nhánh chỉ nhận việc của đơn thuộc chi nhánh mình
    // (việc "sắp rời bỏ" tính theo khách nên vẫn dùng chung)
    public async Task<List<CareTask>> LayDanhSachAsync(int? chiNhanhId = null)
    {
        var now = DateTime.Now;
        var ketQua = new List<CareTask>();

        var donDaGiao = await _db.Orders.AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.OrderDetails).ThenInclude(d => d.Product).ThenInclude(p => p.Category)
            .Where(o => o.TrangThai == OrderStatus.DaGiao && o.User.TrangThai && (chiNhanhId == null || o.ChiNhanhId == chiNhanhId))
            .ToListAsync();

        var daXuLy = await _db.CareActivities.AsNoTracking()
            .Select(c => new { c.LoaiViec, c.ThamChieuId, c.NgayThucHien })
            .ToListAsync();
        bool DaLam(string loai, int id) => daXuLy.Any(c => c.LoaiViec == loai && c.ThamChieuId == id);

        CareTask Tao(Order o, string loai, int thamChieu, string tieuDe, string moTa, DateTime moc, int soNgay, int? productId = null) => new()
        {
            Loai = loai, ThamChieuId = thamChieu, UserId = o.UserId, HoTen = o.User.HoTen, Email = o.User.Email, SDT = o.User.SDT,
            TieuDe = tieuDe, MoTa = moTa, NgayMoc = moc, SoNgay = soNgay, OrderId = o.OrderId, ProductId = productId
        };

        // 1. Đơn đã nhận 3–30 ngày mà còn sản phẩm khách chưa đánh giá
        var daDanhGia = (await _db.Reviews.AsNoTracking().Select(r => new { r.UserId, r.ProductId }).ToListAsync())
            .Select(r => (r.UserId, r.ProductId)).ToHashSet();
        foreach (var o in donDaGiao)
        {
            var ngayNhan = WarrantyPolicy.NgayNhanHang(o)!.Value;
            var soNgay = (now.Date - ngayNhan.Date).Days;
            if (soNgay < DanhGiaTuNgay || soNgay > DanhGiaDenNgay || DaLam(CareTaskType.ChuaDanhGia, o.OrderId)) continue;
            var chuaDG = o.OrderDetails.Where(d => !daDanhGia.Contains((o.UserId, d.ProductId))).Select(d => d.Product.TenSP).Distinct().ToList();
            if (chuaDG.Count == 0) continue;
            ketQua.Add(Tao(o, CareTaskType.ChuaDanhGia, o.OrderId, $"Đơn #{o.OrderId} chưa được đánh giá",
                $"{chuaDG.Count} sản phẩm chưa đánh giá: {string.Join(", ", chuaDG.Take(3))}{(chuaDG.Count > 3 ? "…" : "")}", ngayNhan, soNgay));
        }

        // 2. Bảo hành còn dưới 30 ngày
        foreach (var o in donDaGiao)
        {
            var ngayNhan = WarrantyPolicy.NgayNhanHang(o)!.Value;
            foreach (var d in o.OrderDetails.Where(d => d.Product.BaoHanhThang > 0))
            {
                var t = WarrantyPolicy.TinhThoiHan(ngayNhan, d.Product.BaoHanhThang, now);
                if (!t.ConHanBaoHanh || t.SoNgayConBaoHanh > BaoHanhConDuoiNgay || DaLam(CareTaskType.SapHetBaoHanh, d.OrderDetailId)) continue;
                ketQua.Add(Tao(o, CareTaskType.SapHetBaoHanh, d.OrderDetailId, $"{d.Product.TenSP} sắp hết bảo hành",
                    $"Hết hạn {t.HanBaoHanh:dd/MM/yyyy} (còn {t.SoNgayConBaoHanh} ngày) · đơn #{o.OrderId}", t.HanBaoHanh!.Value, t.SoNgayConBaoHanh, d.ProductId));
            }
        }

        // 3. Vật tư tiêu hao mua lần cuối đã 30–180 ngày -> gợi ý mua lại
        bool LaVatTu(Category c) => c.TenDanhMuc == TenDanhMucVatTu || c.DanhMucCha?.TenDanhMuc == TenDanhMucVatTu;
        var danhMuc = await _db.Categories.AsNoTracking().Include(c => c.DanhMucCha).ToDictionaryAsync(c => c.CategoryId);
        var lanMuaCuoi = donDaGiao
            .SelectMany(o => o.OrderDetails.Select(d => (Order: o, Detail: d, Ngay: WarrantyPolicy.NgayNhanHang(o)!.Value)))
            .Where(x => danhMuc.TryGetValue(x.Detail.Product.CategoryId, out var c) && LaVatTu(c))
            .GroupBy(x => (x.Order.UserId, x.Detail.ProductId))
            .Select(g => g.OrderByDescending(x => x.Ngay).First());
        foreach (var x in lanMuaCuoi)
        {
            var soNgay = (now.Date - x.Ngay.Date).Days;
            if (soNgay < MuaLaiSauNgay || soNgay > MuaLaiToiDaNgay || DaLam(CareTaskType.MuaLaiVatTu, x.Detail.OrderDetailId)) continue;
            ketQua.Add(Tao(x.Order, CareTaskType.MuaLaiVatTu, x.Detail.OrderDetailId, $"Gợi ý mua lại: {x.Detail.Product.TenSP}",
                $"Mua lần cuối {soNgay} ngày trước (SL {x.Detail.SoLuong}) · đơn #{x.Order.OrderId}", x.Ngay, soNgay, x.Detail.ProductId));
        }

        // 4. Khách sắp rời bỏ (cùng quy tắc trang Khách hàng). Đã chăm sóc sau lần mua cuối thì không hiện lại.
        var khach = await _db.Users.AsNoTracking().Where(u => u.Role.RoleName == "KhachHang" && u.TrangThai)
            .Select(u => new { u.UserId, u.HoTen, u.Email, u.SDT, u.NgayTao }).ToListAsync();
        var soLieu = await Controllers.CustomersController.TinhSoLieuAsync(_db, khach.Select(k => (k.UserId, k.NgayTao)).ToList());
        foreach (var k in khach)
        {
            var s = soLieu[k.UserId];
            var (_, co, _) = CustomerSegment.PhanLoai(s, now);
            if (!co.Contains(CustomerSegment.CoSapRoiBo)) continue;
            if (daXuLy.Any(c => c.LoaiViec == CareTaskType.SapRoiBo && c.ThamChieuId == k.UserId && c.NgayThucHien > s.LanMuaGanNhat)) continue;
            var soNgay = (now.Date - s.LanMuaGanNhat!.Value.Date).Days;
            ketQua.Add(new CareTask
            {
                Loai = CareTaskType.SapRoiBo, ThamChieuId = k.UserId, UserId = k.UserId, HoTen = k.HoTen, Email = k.Email, SDT = k.SDT,
                TieuDe = $"{k.HoTen} đã {soNgay} ngày chưa mua",
                MoTa = $"Đã chi {s.TongChiTieu:N0} đ qua {s.SoDonDaGiao} đơn · lần cuối {s.LanMuaGanNhat:dd/MM/yyyy}",
                NgayMoc = s.LanMuaGanNhat.Value, SoNgay = soNgay
            });
        }

        return ketQua;
    }

    // Nội dung email nhắc theo từng loại việc
    public static (string TieuDe, string NoiDungHtml) MauEmail(CareTask t)
    {
        var e = new Func<string?, string?>(System.Net.WebUtility.HtmlEncode);
        var chao = $"<h3>Xin chào {e(t.HoTen)},</h3>";
        var ky = "<p>Trân trọng,<br/>Đội ngũ Chăm sóc khách hàng MedEquip.</p>";
        return t.Loai switch
        {
            CareTaskType.ChuaDanhGia => ("Bạn hài lòng với đơn hàng chứ?",
                chao + $"<p>Cảm ơn bạn đã mua sắm tại MedEquip. Đơn hàng <strong>#{t.OrderId}</strong> đã được giao được {t.SoNgay} ngày.</p>" +
                "<p>Bạn dành ít phút đánh giá sản phẩm giúp chúng tôi nhé — mỗi đánh giá giúp khách hàng khác chọn được thiết bị phù hợp.</p>" +
                "<p>Đăng nhập MedEquip → <strong>Đơn hàng</strong> → <strong>Đánh giá</strong>.</p>" + ky),
            CareTaskType.SapHetBaoHanh => ("Sản phẩm của bạn sắp hết hạn bảo hành",
                chao + $"<p>{e(t.TieuDe)}. {e(t.MoTa)}.</p>" +
                "<p>Nếu thiết bị có dấu hiệu bất thường, hãy gửi yêu cầu bảo hành trước khi hết hạn để được hỗ trợ miễn phí.</p>" +
                "<p>Đăng nhập MedEquip → <strong>Bảo hành &amp; Đổi trả</strong>.</p>" + ky),
            CareTaskType.MuaLaiVatTu => ("Đã đến lúc bổ sung vật tư?",
                chao + $"<p>{e(t.MoTa)}. Có thể bạn sắp cần bổ sung <strong>{e(t.TieuDe.Replace("Gợi ý mua lại: ", ""))}</strong>.</p>" +
                "<p>Bạn có thể đặt lại nhanh trong mục <strong>Đơn hàng → Mua lại</strong>.</p>" + ky),
            _ => ("MedEquip nhớ bạn!",
                chao + "<p>Đã lâu không thấy bạn ghé MedEquip. Chúng tôi vừa cập nhật nhiều thiết bị y tế mới và chương trình khuyến mãi hấp dẫn.</p>" +
                "<p>Ghé thăm cửa hàng để xem những sản phẩm phù hợp với bạn nhé!</p>" + ky)
        };
    }
}
