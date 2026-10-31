using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;
namespace Backend.API.Services;

// Mã OTP 6 số lưu tạm trong bộ nhớ: hết hạn sau vài phút, sai quá 5 lần thì huỷ mã,
// mỗi email phải chờ 60 giây mới được gửi mã mới (chống spam email / dò mã).
public class OtpService
{
    public const int SoLanSaiToiDa = 5;
    public static readonly TimeSpan ThoiGianCho = TimeSpan.FromSeconds(60);

    private readonly IMemoryCache _cache;
    public OtpService(IMemoryCache cache) => _cache = cache;

    private record MaOtp(string Ma, int SoLanSai, DateTimeOffset HetHan);
    private static string Khoa(string mucDich, string email) => $"OTP_{mucDich}_{email.Trim().ToLowerInvariant()}";

    // Trả về số giây còn phải chờ nếu vừa gửi mã gần đây, ngược lại null
    public int? ConPhaiCho(string mucDich, string email) =>
        _cache.TryGetValue<DateTimeOffset>(Khoa(mucDich, email) + "_CHO", out var luc)
            ? Math.Max(1, (int)Math.Ceiling((luc + ThoiGianCho - DateTimeOffset.Now).TotalSeconds))
            : null;

    public string TaoMa(string mucDich, string email, TimeSpan hieuLuc)
    {
        var ma = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var hetHan = DateTimeOffset.Now + hieuLuc;
        _cache.Set(Khoa(mucDich, email), new MaOtp(ma, 0, hetHan), hetHan);
        _cache.Set(Khoa(mucDich, email) + "_CHO", DateTimeOffset.Now, ThoiGianCho);
        return ma;
    }

    // Đúng mã thì xoá luôn (mỗi mã dùng một lần); sai thì tăng số lần sai, quá giới hạn thì huỷ mã
    public bool XacNhan(string mucDich, string email, string? ma)
    {
        var khoa = Khoa(mucDich, email);
        if (!_cache.TryGetValue<MaOtp>(khoa, out var otp) || otp == null) return false;
        if (!string.IsNullOrEmpty(ma) && CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(otp.Ma), System.Text.Encoding.ASCII.GetBytes(ma.Trim())))
        {
            _cache.Remove(khoa);
            return true;
        }
        if (otp.SoLanSai + 1 >= SoLanSaiToiDa) _cache.Remove(khoa);
        else _cache.Set(khoa, otp with { SoLanSai = otp.SoLanSai + 1 }, otp.HetHan);
        return false;
    }
}
