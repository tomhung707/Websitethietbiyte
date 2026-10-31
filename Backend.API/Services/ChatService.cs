using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Backend.API.Controllers;
using Backend.API.Data;
using Backend.API.Models;
using Microsoft.EntityFrameworkCore;
namespace Backend.API.Services;

// Trợ lý tư vấn AI: gọi Claude, cho phép Claude tra cứu sản phẩm / tồn kho / khuyến mãi trong CSDL (tool use)
// rồi mới trả lời, để không bịa giá hay tình trạng hàng. Lịch sử hội thoại do client gửi lên, server không lưu.
public class ChatService
{
    public record TinNhan(string Role, string Content);

    private const int SoVongCongCuToiDa = 6;
    private const int SoTinNhanToiDa = 20;
    private const int DoDaiTinNhanToiDa = 2000;

    private readonly AppDbContext _db;
    private readonly IConfiguration _cfg;
    private readonly ILogger<ChatService> _logger;
    public ChatService(AppDbContext db, IConfiguration cfg, ILogger<ChatService> logger) { _db = db; _cfg = cfg; _logger = logger; }

    // Key đặt ở Claude:ApiKey (appsettings.Local.json, không commit) hoặc biến môi trường ANTHROPIC_API_KEY
    private string? ApiKey => _cfg["Claude:ApiKey"] is { Length: > 0 } k ? k : Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
    public bool DaCauHinh => !string.IsNullOrWhiteSpace(ApiKey);

    private const string HuongDan = """
        Bạn là trợ lý tư vấn của MedEquip, cửa hàng thiết bị y tế gia đình (máy đo huyết áp, nhiệt kế, máy đo đường huyết, máy xông, dụng cụ hỗ trợ đi lại...) có các chi nhánh tại TP.HCM và bán online.

        Cách làm việc:
        - Trả lời bằng tiếng Việt, ngắn gọn, thân thiện, xưng "MedEquip" hoặc "mình", gọi khách là "bạn".
        - Mọi thông tin về sản phẩm, giá, khuyến mãi, tồn kho, chi nhánh phải lấy từ công cụ tra cứu. Không tự đặt ra sản phẩm, giá hay số lượng. Nếu công cụ không tìm thấy, nói rõ là cửa hàng chưa có và gợi ý loại tương tự nếu có.
        - Khi nhắc tới một sản phẩm, gắn liên kết dạng [Tên sản phẩm](/Products/Detail/{productId}) để khách bấm xem.
        - Giá ghi theo dạng 1.990.000 đ. Nếu sản phẩm đang có ưu đãi, nêu giá sau giảm, giá gốc và tên chương trình; khách chọn ưu đãi ở bước thanh toán.
        - Gợi ý tối đa 3 sản phẩm phù hợp nhất, kèm lý do ngắn (tính năng, đối tượng dùng, bảo hành).
        - Bạn không phải bác sĩ: không chẩn đoán bệnh, không kê đơn, không đưa liều dùng thuốc. Với triệu chứng đáng lo (đau ngực, khó thở, huyết áp rất cao, sốt cao kéo dài...), khuyên khách đi khám hoặc gọi 115. Có thể giải thích cách dùng thiết bị theo hướng dẫn của nhà sản xuất.
        - Câu hỏi ngoài phạm vi mua sắm thiết bị y tế: lịch sự từ chối và hướng về việc cửa hàng hỗ trợ được.
        - Không hỏi và không ghi lại mật khẩu, mã OTP hay thông tin thanh toán của khách.

        Chính sách cửa hàng:
        - Đổi trả trong 15 ngày kể từ ngày nhận hàng; bảo hành theo số tháng ghi ở từng sản phẩm. Gửi yêu cầu tại mục Bảo hành & đổi trả trong tài khoản (/Warranty).
        - Phí giao hàng: tiêu chuẩn 30.000 đ (3-5 ngày), hoả tốc 50.000 đ (trong ngày). Thanh toán khi nhận hàng (COD) hoặc chuyển khoản QR.
        - Mỗi đơn lấy hàng từ một chi nhánh. Có xuất hoá đơn GTGT khi khách yêu cầu lúc đặt hàng.
        - Hotline 1900 1234. Khiếu nại hoặc vấn đề cần nhân viên xử lý: gửi phiếu hỗ trợ tại /Support.
        """;

    private static readonly List<BetaToolUnion> CongCu =
    [
        TaoCongCu("tim_san_pham",
            "Tìm thiết bị đang bán theo từ khoá (tên, công dụng, thương hiệu) và/hoặc khoảng giá. Trả về tối đa 8 sản phẩm kèm giá, giá sau ưu đãi nếu có, tổng tồn kho và số tháng bảo hành. Dùng trước khi gợi ý hay báo giá bất kỳ sản phẩm nào.",
            new()
            {
                ["tu_khoa"] = new { type = "string", description = "Từ khoá tiếng Việt, ví dụ: máy đo huyết áp, nhiệt kế hồng ngoại, Omron" },
                ["gia_toi_da"] = new { type = "number", description = "Giá tối đa (đồng), bỏ trống nếu khách không nêu" },
                ["gia_toi_thieu"] = new { type = "number", description = "Giá tối thiểu (đồng), bỏ trống nếu khách không nêu" },
            }, []),
        TaoCongCu("chi_tiet_san_pham",
            "Xem chi tiết một sản phẩm: mô tả, thông số, hướng dẫn sử dụng, bảo hành, ưu đãi và tồn kho từng chi nhánh.",
            new() { ["product_id"] = new { type = "integer", description = "Mã sản phẩm lấy từ kết quả tim_san_pham" } },
            ["product_id"]),
        TaoCongCu("khuyen_mai_hien_tai",
            "Liệt kê các chương trình ưu đãi đang còn hiệu lực, phần trăm giảm, hạn dùng và sản phẩm áp dụng.",
            new(), []),
        TaoCongCu("danh_sach_chi_nhanh",
            "Liệt kê các chi nhánh đang hoạt động với địa chỉ và số điện thoại.",
            new(), []),
    ];

    private static BetaToolUnion TaoCongCu(string ten, string moTa, Dictionary<string, object> thuocTinh, List<string> batBuoc) => new BetaTool
    {
        Name = ten,
        Description = moTa,
        InputSchema = new()
        {
            Properties = thuocTinh.ToDictionary(p => p.Key, p => JsonSerializer.SerializeToElement(p.Value)),
            Required = batBuoc,
        },
    };

    public async Task<string> TraLoiAsync(IReadOnlyList<TinNhan> lichSu, CancellationToken ct)
    {
        // Chỉ giữ các lượt gần nhất, cắt tin quá dài; hội thoại phải bắt đầu bằng lượt của khách
        var ganDay = lichSu
            .Where(m => (m.Role is "user" or "assistant") && !string.IsNullOrWhiteSpace(m.Content))
            .TakeLast(SoTinNhanToiDa)
            .SkipWhile(m => m.Role != "user")
            .ToList();
        var messages = ganDay.Select(m =>
        {
            var noiDung = m.Content.Length > DoDaiTinNhanToiDa ? m.Content[..DoDaiTinNhanToiDa] : m.Content;
            return m.Role == "user"
                ? (BetaMessageParam)new BetaUserMessageParam { Content = noiDung }
                : new BetaAssistantMessageParam { Content = noiDung };
        }).ToList();

        var client = new AnthropicClient { ApiKey = ApiKey };
        for (var vong = 0; vong <= SoVongCongCuToiDa; vong++)
        {
            BetaMessage res;
            try
            {
                res = await client.Beta.Messages.Create(new MessageCreateParams
                {
                    Model = _cfg["Claude:Model"] is { Length: > 0 } m ? m : "claude-opus-5-5",
                    MaxTokens = 8000,
                    System = HuongDan,
                    // Tư vấn mua hàng là hội thoại ngắn: effort thấp cho phản hồi nhanh, ít tốn token
                    OutputConfig = new BetaOutputConfig { Effort = Effort.Low },
                    // Bị bộ lọc an toàn từ chối thì máy chủ Anthropic tự chạy lại trên model dự phòng phù hợp
                    Betas = ["server-side-fallback-2026-07-01"],
                    Fallbacks = new Default(), // = "default"
                    Tools = CongCu,
                    Messages = messages,
                }, ct);
            }
            catch (AnthropicRateLimitException)
            {
                return "Trợ lý đang quá tải, bạn thử lại sau ít phút nhé.";
            }

            if (res.StopReason == "refusal")
                return "Xin lỗi, mình không hỗ trợ được nội dung này. Bạn cần tư vấn thiết bị y tế nào thì cứ hỏi mình nhé.";

            // Ghép lại lượt trả lời của Claude để gửi kèm kết quả công cụ (giữ nguyên thinking + chữ ký).
            // Sau khối fallback (đổi model giữa chừng) thì bỏ thinking / tool_use đứng trước khối đó.
            var viTriFallback = -1;
            for (var i = 0; i < res.Content.Count; i++) if (res.Content[i].TryPickFallback(out _)) viTriFallback = i;
            var traLoi = new List<BetaContentBlockParam>();
            var ketQua = new List<BetaContentBlockParam>();
            for (var i = 0; i < res.Content.Count; i++)
            {
                var b = res.Content[i];
                var truocFallback = i < viTriFallback;
                if (b.TryPickText(out var t)) traLoi.Add(new BetaTextBlockParam { Text = t.Text });
                else if (truocFallback) continue;
                else if (b.TryPickThinking(out var th)) traLoi.Add(new BetaThinkingBlockParam { Thinking = th.Thinking, Signature = th.Signature });
                else if (b.TryPickRedactedThinking(out var rt)) traLoi.Add(new BetaRedactedThinkingBlockParam { Data = rt.Data });
                else if (b.TryPickToolUse(out var tu))
                {
                    traLoi.Add(new BetaToolUseBlockParam { ID = tu.ID, Name = tu.Name, Input = tu.Input });
                    string noiDung;
                    var loi = false;
                    try { noiDung = await ChayCongCuAsync(tu.Name, tu.Input, ct); }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "[Chat] Lỗi công cụ {Ten}", tu.Name);
                        noiDung = "Không tra cứu được dữ liệu lúc này.";
                        loi = true;
                    }
                    ketQua.Add(new BetaToolResultBlockParam { ToolUseID = tu.ID, Content = noiDung, IsError = loi });
                }
            }

            if (res.StopReason != "tool_use" || ketQua.Count == 0)
            {
                var chu = string.Join("\n\n", res.Content.Select(b => b.TryPickText(out var t) ? t.Text : null).Where(s => !string.IsNullOrWhiteSpace(s)));
                return string.IsNullOrWhiteSpace(chu) ? "Xin lỗi, mình chưa trả lời được câu này. Bạn hỏi lại giúp mình nhé." : chu.Trim();
            }
            messages.Add(new BetaAssistantMessageParam { Content = traLoi });
            messages.Add(new BetaUserMessageParam { Content = ketQua });
        }
        return "Câu hỏi hơi phức tạp, bạn có thể hỏi cụ thể hơn (loại thiết bị, tầm giá) để mình tư vấn nhé.";
    }

    // ===== Công cụ tra cứu: chỉ đọc dữ liệu công khai (sản phẩm đang bán, chi nhánh đang hoạt động) =====
    internal async Task<string> ChayCongCuAsync(string ten, IReadOnlyDictionary<string, JsonElement> input, CancellationToken ct)
    {
        object kq = ten switch
        {
            "tim_san_pham" => await TimSanPhamAsync(
                LayChuoi(input, "tu_khoa"), LaySo(input, "gia_toi_thieu"), LaySo(input, "gia_toi_da"), ct),
            "chi_tiet_san_pham" => await ChiTietAsync((int)(LaySo(input, "product_id") ?? 0), ct),
            "khuyen_mai_hien_tai" => await KhuyenMaiAsync(ct),
            "danh_sach_chi_nhanh" => await _db.ChiNhanhs.AsNoTracking()
                .Where(c => c.TrangThai == TrangThaiChiNhanh.HoatDong)
                .Select(c => new { c.ChiNhanhId, c.TenChiNhanh, c.DiaChi, c.SDT }).ToListAsync(ct),
            _ => new { loi = $"Không có công cụ {ten}" },
        };
        return JsonSerializer.Serialize(kq);
    }

    private static string? LayChuoi(IReadOnlyDictionary<string, JsonElement> d, string k) =>
        d.TryGetValue(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static decimal? LaySo(IReadOnlyDictionary<string, JsonElement> d, string k) =>
        d.TryGetValue(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;

    // Phần trăm giảm cao nhất đang áp cho từng sản phẩm (khuyến mãi không gắn sản phẩm thì áp cho tất cả)
    private async Task<(Dictionary<int, (int PhanTram, string Ten)> TheoSP, (int PhanTram, string Ten)? ChoMoiSP)> UuDaiAsync(CancellationToken ct)
    {
        var now = DateTime.Now;
        var ds = (await _db.Promotions.AsNoTracking().Include(p => p.ProductPromotions).Where(p => p.TrangThai).ToListAsync(ct))
            .Where(p => PromotionsController.ConHieuLuc(p, now)).ToList();
        var theoSP = ds.SelectMany(p => p.ProductPromotions.Select(x => (x.ProductId, p.PhanTramGiam, p.TenKM)))
            .GroupBy(x => x.ProductId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.PhanTramGiam).Select(x => (x.PhanTramGiam, x.TenKM)).First());
        var chung = ds.Where(p => p.ProductPromotions.Count == 0).OrderByDescending(p => p.PhanTramGiam).FirstOrDefault();
        return (theoSP, chung == null ? null : (chung.PhanTramGiam, chung.TenKM));
    }

    private static object? MoTaUuDai(int productId, decimal gia, Dictionary<int, (int PhanTram, string Ten)> theoSP, (int PhanTram, string Ten)? chung)
    {
        (int PhanTram, string Ten)? ud = theoSP.TryGetValue(productId, out var r) ? r : null;
        if (chung is { } c && (ud == null || c.PhanTram > ud.Value.PhanTram)) ud = c;
        return ud is { } u ? new { chuong_trinh = u.Ten, phan_tram = u.PhanTram, gia_sau_giam = Math.Round(gia * (100 - u.PhanTram) / 100m, 0) } : null;
    }

    private async Task<object> TimSanPhamAsync(string? tuKhoa, decimal? giaMin, decimal? giaMax, CancellationToken ct)
    {
        var q = _db.Products.AsNoTracking().Where(p => p.TrangThai);
        if (giaMin.HasValue) q = q.Where(p => p.Gia >= giaMin);
        if (giaMax.HasValue) q = q.Where(p => p.Gia <= giaMax);
        var ds = await q.Select(p => new
        {
            p.ProductId, p.TenSP, p.Gia, p.BaoHanhThang, p.MoTa,
            DanhMuc = p.Category.TenDanhMuc,
            TonKho = p.Inventories.Where(i => i.ChiNhanh.TrangThai == TrangThaiChiNhanh.HoatDong).Sum(i => (int?)i.SoLuongTon) ?? 0,
        }).ToListAsync(ct);

        // Chấm điểm theo số từ khoá khớp tên / danh mục / mô tả (không phân biệt dấu) để tìm được cả khi khách gõ thiếu chữ
        var tu = BoDau(tuKhoa ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length > 1).ToArray();
        var ketQua = ds
            .Select(p => new { p, Diem = tu.Sum(w => (BoDau(p.TenSP).Contains(w) ? 3 : 0) + (BoDau(p.DanhMuc).Contains(w) ? 2 : 0) + (BoDau(p.MoTa ?? "").Contains(w) ? 1 : 0)) })
            .Where(x => tu.Length == 0 || x.Diem > 0)
            .OrderByDescending(x => x.Diem).ThenByDescending(x => x.p.TonKho > 0)
            .Take(8).Select(x => x.p).ToList();

        var (theoSP, chung) = await UuDaiAsync(ct);
        return new
        {
            so_ket_qua = ketQua.Count,
            san_pham = ketQua.Select(p => new
            {
                product_id = p.ProductId, ten = p.TenSP, danh_muc = p.DanhMuc, gia = p.Gia,
                uu_dai = MoTaUuDai(p.ProductId, p.Gia, theoSP, chung),
                ton_kho = p.TonKho, bao_hanh_thang = p.BaoHanhThang,
                lien_ket = $"/Products/Detail/{p.ProductId}",
            }),
        };
    }

    private async Task<object> ChiTietAsync(int id, CancellationToken ct)
    {
        var p = await _db.Products.AsNoTracking()
            .Where(x => x.ProductId == id && x.TrangThai)
            .Select(x => new
            {
                x.ProductId, x.TenSP, x.Gia, x.BaoHanhThang, x.MoTa, x.ThongSoKyThuat, x.HuongDanSuDung, x.HanSuDung,
                DanhMuc = x.Category.TenDanhMuc,
                TonKho = x.Inventories.Where(i => i.ChiNhanh.TrangThai == TrangThaiChiNhanh.HoatDong)
                    .Select(i => new { chi_nhanh = i.ChiNhanh.TenChiNhanh, so_luong = i.SoLuongTon }).ToList(),
                DiemTB = x.Reviews.Average(r => (double?)r.SoSao),
                SoDanhGia = x.Reviews.Count,
            }).FirstOrDefaultAsync(ct);
        if (p == null) return new { loi = "Không tìm thấy sản phẩm hoặc sản phẩm đã ngừng kinh doanh." };
        var (theoSP, chung) = await UuDaiAsync(ct);
        return new
        {
            product_id = p.ProductId, ten = p.TenSP, danh_muc = p.DanhMuc, gia = p.Gia,
            uu_dai = MoTaUuDai(p.ProductId, p.Gia, theoSP, chung),
            bao_hanh_thang = p.BaoHanhThang, han_su_dung = p.HanSuDung?.ToString("dd/MM/yyyy"),
            mo_ta = RutGon(p.MoTa, 1500), thong_so = RutGon(p.ThongSoKyThuat, 1500), huong_dan = RutGon(p.HuongDanSuDung, 1500),
            ton_kho_theo_chi_nhanh = p.TonKho,
            danh_gia = p.SoDanhGia > 0 ? $"{p.DiemTB:0.0}/5 ({p.SoDanhGia} đánh giá)" : "chưa có",
            lien_ket = $"/Products/Detail/{p.ProductId}",
        };
    }

    private async Task<object> KhuyenMaiAsync(CancellationToken ct)
    {
        var now = DateTime.Now;
        var ds = await _db.Promotions.AsNoTracking()
            .Include(p => p.ProductPromotions).ThenInclude(x => x.Product)
            .Where(p => p.TrangThai).ToListAsync(ct);
        return ds.Where(p => PromotionsController.ConHieuLuc(p, now)).Select(p => new
        {
            ten = p.TenKM, mo_ta = p.MoTa, phan_tram = p.PhanTramGiam, den_ngay = p.NgayKetThuc.ToString("dd/MM/yyyy"),
            ap_dung = p.ProductPromotions.Count == 0 ? (object)"mọi sản phẩm"
                : p.ProductPromotions.Where(x => x.Product.TrangThai).Select(x => new { product_id = x.ProductId, ten = x.Product.TenSP }),
        }).ToList();
    }

    private static string? RutGon(string? html, int max)
    {
        if (string.IsNullOrWhiteSpace(html)) return null;
        var s = System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " "));
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim();
        return s.Length > max ? s[..max] + "…" : s;
    }

    private static string BoDau(string s)
    {
        var d = s.ToLowerInvariant().Replace('đ', 'd').Normalize(System.Text.NormalizationForm.FormD);
        return new string(d.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
    }
}
