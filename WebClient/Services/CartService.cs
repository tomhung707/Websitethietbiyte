using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using WebClient.Models;
namespace WebClient.Services;
public class CartService
{
    private const string SessionKey = "GioHang";
    private readonly IHttpContextAccessor _accessor;
    public CartService(IHttpContextAccessor accessor) => _accessor = accessor;
    private ISession Session => _accessor.HttpContext!.Session;
    public Cart LayGioHang()
    {
        var json = Session.GetString(SessionKey);
        return json == null ? new Cart() : JsonConvert.DeserializeObject<Cart>(json)!;
    }
    private void Luu(Cart cart) => Session.SetString(SessionKey, JsonConvert.SerializeObject(cart));
    public void ThemVaoGio(CartItem item)
    {
        var cart = LayGioHang();
        var existing = cart.Items.FirstOrDefault(i => i.ProductId == item.ProductId);
        if (existing != null) existing.SoLuong += item.SoLuong;
        else cart.Items.Add(item);
        Luu(cart);
    }
    public void CapNhatSoLuong(int productId, int soLuong)
    {
        var cart = LayGioHang();
        var item = cart.Items.FirstOrDefault(i => i.ProductId == productId);
        if (item == null) return;
        if (soLuong <= 0) cart.Items.Remove(item);
        else item.SoLuong = soLuong;
        Luu(cart);
    }
    public void XoaKhoiGio(int productId)
    {
        var cart = LayGioHang();
        cart.Items.RemoveAll(i => i.ProductId == productId);
        Luu(cart);
    }
    public void XoaHetGio() => Session.Remove(SessionKey);

    // Số tiền giảm của một mã cho giỏ, đúng quy tắc server: mã có gắn sản phẩm chỉ giảm cho các sản phẩm đó, không gắn thì giảm cả giỏ
    public static decimal TienGiam(Cart cart, JObject km)
    {
        var sp = km["sanPham"]?.ToObject<List<int>>() ?? new List<int>();
        var tien = cart.Items.Where(i => sp.Count == 0 || sp.Contains(i.ProductId)).Sum(i => i.ThanhTien);
        return Math.Round(tien * km.Value<int>("phanTramGiam") / 100m, 0, MidpointRounding.AwayFromZero);
    }
    // Ưu đãi hiện tại có lợi nhất cho giỏ (server tự áp mã này khi khách không chọn mã khác)
    public static JObject? UuDaiTotNhat(Cart cart, IEnumerable<JObject> dsKM) =>
        dsKM.Where(k => TienGiam(cart, k) > 0).OrderByDescending(k => TienGiam(cart, k)).FirstOrDefault();
    public static bool ApDungCho(JObject km, int productId)
    {
        var sp = km["sanPham"]?.ToObject<List<int>>() ?? new List<int>();
        return sp.Count == 0 || sp.Contains(productId);
    }
}