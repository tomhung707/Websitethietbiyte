namespace WebClient.Services;

// API trả 401 cho một request có gửi token nghĩa là token hết hạn hoặc tài khoản vừa bị khoá
// -> đăng xuất để lần tải trang sau người dùng phải đăng nhập lại.
public class PhienHetHanHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _accessor;
    public PhienHetHanHandler(IHttpContextAccessor accessor) => _accessor = accessor;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var res = await base.SendAsync(request, cancellationToken);
        if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized && request.Headers.Authorization != null)
        {
            // Chỉ xoá thông tin đăng nhập, giữ lại giỏ hàng trong phiên
            var session = _accessor.HttpContext?.Session;
            foreach (var khoa in new[] { "Token", "HoTen", "RoleName" }) session?.Remove(khoa);
        }
        return res;
    }
}
