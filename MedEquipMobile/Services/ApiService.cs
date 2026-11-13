using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MedEquipMobile.Models;

namespace MedEquipMobile.Services;

public class ApiService
{
    private readonly HttpClient _httpClient;
    private string _token;

    public ApiService()
    {
        // Bypass SSL certificate validation for local development on Android emulator
        var handler = new HttpsClientHandlerService().GetPlatformMessageHandler();
        _httpClient = handler != null ? new HttpClient(handler) : new HttpClient();
        
        _httpClient.BaseAddress = new Uri(Constants.ApiUrl + "/");
        // Lần gọi đầu sau khi API vừa khởi động có thể chậm (EF Core khởi tạo), 5 giây là không đủ
        _httpClient.Timeout = TimeSpan.FromSeconds(15);

        // Load token if saved in preferences
        // shortcut: token lưu ở Preferences (không mã hoá), đủ cho demo trên máy ảo; trước khi phát hành thật thì chuyển sang SecureStorage
        var savedToken = Preferences.Get("AuthToken", string.Empty);
        if (!string.IsNullOrEmpty(savedToken))
        {
            SetToken(savedToken);
        }
    }

    public void SetToken(string token)
    {
        _token = token;
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }
    
    public void ClearToken()
    {
        _token = null;
        _httpClient.DefaultRequestHeaders.Authorization = null;
        Preferences.Remove("AuthToken");
        Preferences.Remove("UserId");
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest req)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("Auth/login", req);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<AuthResponse>();
                if (result != null && !string.IsNullOrEmpty(result.Token))
                {
                    SetToken(result.Token);
                }
                return result;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Login error: {ex.Message}");
        }
        return null;
    }

    // API trả lỗi dạng { message = "..." }; lấy câu đó để báo cho người dùng
    private static async Task<string> DocThongBaoLoi(HttpResponseMessage response, string macDinh)
    {
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (doc.RootElement.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                return m.GetString() ?? macDinh;
        }
        catch { }
        return macDinh;
    }

    // Gửi mã OTP đăng ký về email, API bắt buộc mã này khi đăng ký
    public async Task<(bool ThanhCong, string ThongBao)> GuiOtpDangKyAsync(string email)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("Auth/send-otp", new { Email = email });
            if (response.IsSuccessStatusCode)
                return (true, "Đã gửi mã OTP tới email của bạn, mã có hiệu lực 5 phút.");
            return (false, await DocThongBaoLoi(response, "Không gửi được mã OTP."));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SendOtp error: {ex.Message}");
            return (false, "Không kết nối được máy chủ.");
        }
    }

    public async Task<(AuthResponse? KetQua, string ThongBao)> RegisterAsync(RegisterRequest req)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("Auth/register", req);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<AuthResponse>();
                if (result != null && !string.IsNullOrEmpty(result.Token))
                    SetToken(result.Token);
                return (result, "");
            }
            return (null, await DocThongBaoLoi(response, "Email đã tồn tại hoặc thông tin không hợp lệ."));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Register error: {ex.Message}");
            return (null, "Không kết nối được máy chủ.");
        }
    }

    public async Task<List<Category>> GetCategoriesAsync()
    {
        try 
        {
            return await _httpClient.GetFromJsonAsync<List<Category>>("Categories") ?? new List<Category>();
        } 
        catch (Exception ex)
        { 
            System.Diagnostics.Debug.WriteLine($"GetCategories error: {ex.Message}");
            return new List<Category>(); 
        }
    }

    public Task<List<Product>> GetLatestProductsAsync() => GetProductsAsync(null, null);

    // Lọc giống WebClient: keyword theo tên, categoryId gồm cả danh mục con
    public async Task<List<Product>> GetProductsAsync(string? keyword, int? categoryId)
    {
        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var url = "Products?pageSize=50";
            if (!string.IsNullOrWhiteSpace(keyword)) url += $"&keyword={Uri.EscapeDataString(keyword.Trim())}";
            if (categoryId.HasValue) url += $"&categoryId={categoryId.Value}";
            var res = await _httpClient.GetAsync(url);
            if (res.IsSuccessStatusCode)
            {
                var content = await res.Content.ReadAsStringAsync();
                var pagedData = JsonSerializer.Deserialize<ProductListResponse>(content, options);
                if (pagedData?.Items != null && pagedData.Items.Count > 0)
                {
                    return pagedData.Items;
                }
                var directList = JsonSerializer.Deserialize<List<Product>>(content, options);
                return directList ?? new List<Product>();
            }
        }
        catch (Exception ex)
        { 
            System.Diagnostics.Debug.WriteLine($"GetLatestProducts error: {ex.Message}");
        }
        return new List<Product>();
    }

    public async Task<List<Product>> GetRecommendedProductsAsync(int userId)
    {
        try 
        {
            // API gợi ý Top-K lấy khách từ token đăng nhập, userId chỉ để biết đã đăng nhập hay chưa
            var res = await _httpClient.GetAsync("Recommendation/top-k?k=6");
            if (res.IsSuccessStatusCode)
            {
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var content = await res.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<List<Product>>(content, options) ?? await GetLatestProductsAsync();
            }
        }
        catch (Exception ex)
        { 
            System.Diagnostics.Debug.WriteLine($"GetRecommendedProducts error: {ex.Message}");
        }
        return await GetLatestProductsAsync();
    }

    public async Task<ProductDetail> GetProductDetailAsync(int productId)
    {
        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var res = await _httpClient.GetAsync($"Products/{productId}");
            if (res.IsSuccessStatusCode)
            {
                var content = await res.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<ProductDetail>(content, options);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GetProductDetail error: {ex.Message}");
        }
        return null;
    }

    public async Task<List<Order>> GetMyOrdersAsync()
    {
        try
        {
            var savedToken = Preferences.Get("AuthToken", string.Empty);
            if (!string.IsNullOrEmpty(savedToken))
            {
                SetToken(savedToken);
            }

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var res = await _httpClient.GetAsync("Orders");
            if (res.IsSuccessStatusCode)
            {
                var content = await res.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<List<Order>>(content, options) ?? new List<Order>();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GetMyOrders error: {ex.Message}");
        }
        return new List<Order>();
    }

    // Trả về null nếu đặt thành công, ngược lại là thông báo lỗi để hiện cho khách
    public async Task<string?> PlaceOrderAsync(OrderCreateDto req)
    {
        try
        {
            var savedToken = Preferences.Get("AuthToken", string.Empty);
            if (string.IsNullOrEmpty(savedToken))
            {
                return "Vui lòng đăng nhập (tab Tài khoản) trước khi đặt hàng.";
            }
            SetToken(savedToken);

            var res = await _httpClient.PostAsJsonAsync("Orders", req);
            if (res.IsSuccessStatusCode) return null;
            if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                return "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.";
            return DocLoi(await res.Content.ReadAsStringAsync());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PlaceOrder error: {ex.Message}");
            return $"Không kết nối được máy chủ {Constants.BaseUrl}.";
        }
    }

    // API trả lỗi dạng { message } hoặc ValidationProblem { errors: { field: [..] } }
    private static string DocLoi(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("message", out var msg)) return msg.GetString() ?? "Thao tác thất bại.";
            if (root.TryGetProperty("errors", out var errors))
            {
                foreach (var field in errors.EnumerateObject())
                    foreach (var e in field.Value.EnumerateArray())
                        return e.GetString() ?? "Thao tác thất bại.";
            }
        }
        catch (JsonException) { }
        return "Thao tác thất bại, vui lòng thử lại.";
    }

    // Ghi hành vi "xem" để thuật toán gợi ý Top-K học từ app giống như trên web
    public async Task RecordProductViewAsync(int productId)
    {
        if (string.IsNullOrEmpty(Preferences.Get("AuthToken", string.Empty))) return;
        try
        {
            await _httpClient.PostAsync($"Products/{productId}/xem", null);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"RecordProductView error: {ex.Message}");
        }
    }

    // Ghi hành vi "thêm vào giỏ hàng" (giỏ hàng của app lưu trên máy nên phải báo cho API)
    public async Task RecordAddToCartAsync(int productId)
    {
        if (string.IsNullOrEmpty(Preferences.Get("AuthToken", string.Empty))) return;
        try
        {
            await _httpClient.PostAsync($"Products/{productId}/gio-hang", null);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"RecordAddToCart error: {ex.Message}");
        }
    }

    public async Task<List<WarrantyItem>> GetWarrantyItemsAsync()
    {
        try
        {
            var savedToken = Preferences.Get("AuthToken", string.Empty);
            if (string.IsNullOrEmpty(savedToken)) return new List<WarrantyItem>();
            SetToken(savedToken);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return await _httpClient.GetFromJsonAsync<List<WarrantyItem>>("Warranty/eligible-products", options) ?? new List<WarrantyItem>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GetWarrantyItems error: {ex.Message}");
            return new List<WarrantyItem>();
        }
    }

    // ===== Thông báo trạng thái đơn hàng =====
    public async Task<List<NotificationItem>> GetNotificationsAsync()
    {
        try
        {
            var savedToken = Preferences.Get("AuthToken", string.Empty);
            if (string.IsNullOrEmpty(savedToken)) return new List<NotificationItem>();
            SetToken(savedToken);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return await _httpClient.GetFromJsonAsync<List<NotificationItem>>("Notifications", options) ?? new List<NotificationItem>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GetNotifications error: {ex.Message}");
            return new List<NotificationItem>();
        }
    }

    public async Task<int> GetUnreadNotificationCountAsync()
    {
        try
        {
            var savedToken = Preferences.Get("AuthToken", string.Empty);
            if (string.IsNullOrEmpty(savedToken)) return 0;
            SetToken(savedToken);
            var res = await _httpClient.GetFromJsonAsync<JsonElement>("Notifications/unread-count");
            return res.TryGetProperty("soChuaDoc", out var v) ? v.GetInt32() : 0;
        }
        catch
        {
            return 0;
        }
    }

    public async Task MarkNotificationReadAsync(int id)
    {
        try { await _httpClient.PutAsync($"Notifications/{id}/read", null); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"MarkNotificationRead error: {ex.Message}"); }
    }

    public async Task MarkAllNotificationsReadAsync()
    {
        try { await _httpClient.PutAsync("Notifications/read-all", null); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"MarkAllNotificationsRead error: {ex.Message}"); }
    }

    public async Task<List<WarrantyRequestItem>> GetWarrantyRequestsAsync()
    {
        try
        {
            var savedToken = Preferences.Get("AuthToken", string.Empty);
            if (string.IsNullOrEmpty(savedToken)) return new List<WarrantyRequestItem>();
            SetToken(savedToken);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return await _httpClient.GetFromJsonAsync<List<WarrantyRequestItem>>("Warranty/requests", options) ?? new List<WarrantyRequestItem>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GetWarrantyRequests error: {ex.Message}");
            return new List<WarrantyRequestItem>();
        }
    }

    // Gửi yêu cầu kèm ảnh/video (multipart giống form trên WebClient). Trả về null nếu thành công
    public async Task<string?> SubmitWarrantyAsync(int orderDetailId, string loaiYeuCau, string vanDe, string moTa, IEnumerable<FileResult> files)
    {
        try
        {
            var savedToken = Preferences.Get("AuthToken", string.Empty);
            if (string.IsNullOrEmpty(savedToken)) return "Vui lòng đăng nhập trước khi gửi yêu cầu.";
            SetToken(savedToken);

            using var form = new MultipartFormDataContent
            {
                { new StringContent(orderDetailId.ToString()), "OrderDetailId" },
                { new StringContent(loaiYeuCau), "LoaiYeuCau" },
                { new StringContent(vanDe), "VanDeGapPhai" },
                { new StringContent(moTa), "MoTaChiTiet" }
            };
            foreach (var f in files)
            {
                var stream = await f.OpenReadAsync();
                var content = new StreamContent(stream);
                content.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(f.ContentType) ? "application/octet-stream" : f.ContentType);
                form.Add(content, "Images", f.FileName);
            }

            // Tải ảnh/video có thể lâu hơn timeout mặc định
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            var res = await _httpClient.PostAsync("Warranty/requests", form, cts.Token);
            if (res.IsSuccessStatusCode) return null;
            var body = await res.Content.ReadAsStringAsync();
            // API trả lỗi dạng chuỗi JSON ("...") hoặc { message }
            var b = body.TrimStart();
            if (b.StartsWith("\"")) return JsonSerializer.Deserialize<string>(b) ?? "Gửi yêu cầu thất bại.";
            return b.StartsWith("{") ? DocLoi(body) : body;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SubmitWarranty error: {ex.Message}");
            return $"Không gửi được yêu cầu: {ex.Message}";
        }
    }

    public async Task<List<ChiNhanh>> GetChiNhanhAsync()
    {
        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return await _httpClient.GetFromJsonAsync<List<ChiNhanh>>("chinhanh/cong-khai", options) ?? new List<ChiNhanh>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GetChiNhanh error: {ex.Message}");
            return new List<ChiNhanh>();
        }
    }

    public async Task<List<KhuyenMaiHieuLuc>> GetKhuyenMaiHieuLucAsync()
    {
        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return await _httpClient.GetFromJsonAsync<List<KhuyenMaiHieuLuc>>("promotions/hieu-luc", options) ?? new List<KhuyenMaiHieuLuc>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GetKhuyenMaiHieuLuc error: {ex.Message}");
            return new List<KhuyenMaiHieuLuc>();
        }
    }

    public async Task<List<Tinh>> GetTinhAsync()
    {
        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return await _httpClient.GetFromJsonAsync<List<Tinh>>("diachi/tinh", options) ?? new List<Tinh>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GetTinh error: {ex.Message}");
            return new List<Tinh>();
        }
    }

    public async Task<List<PhuongXa>> GetPhuongXaAsync(int tinhId)
    {
        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return await _httpClient.GetFromJsonAsync<List<PhuongXa>>($"diachi/phuong-xa/{tinhId}", options) ?? new List<PhuongXa>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GetPhuongXa error: {ex.Message}");
            return new List<PhuongXa>();
        }
    }

    public async Task<UserProfileDto> GetProfileAsync()
    {
        try
        {
            var savedToken = Preferences.Get("AuthToken", string.Empty);
            if (!string.IsNullOrEmpty(savedToken))
            {
                SetToken(savedToken);
            }

            var res = await _httpClient.GetAsync("Auth/profile");
            if (res.IsSuccessStatusCode)
            {
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                return await res.Content.ReadFromJsonAsync<UserProfileDto>(options);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GetProfile error: {ex.Message}");
        }
        return null;
    }

    public async Task<bool> ChangePasswordAsync(string oldPassword, string newPassword)
    {
        try
        {
            var savedToken = Preferences.Get("AuthToken", string.Empty);
            if (!string.IsNullOrEmpty(savedToken))
            {
                SetToken(savedToken);
            }

            var req = new { OldPassword = oldPassword, NewPassword = newPassword };
            var res = await _httpClient.PostAsJsonAsync("Auth/change-password", req);
            return res.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"ChangePassword error: {ex.Message}");
            return false;
        }
    }
}

// Helper to bypass SSL on Android emulator
public class HttpsClientHandlerService
{
    public HttpMessageHandler GetPlatformMessageHandler()
    {
#if ANDROID
        var handler = new Xamarin.Android.Net.AndroidMessageHandler();
#if DEBUG
        // Chỉ bản debug (máy ảo + chứng chỉ dev) mới bỏ qua kiểm tra chứng chỉ; bản phát hành kiểm tra thật
        handler.ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true;
#endif
        return handler;
#elif IOS
        var handler = new NSUrlSessionHandler();
#if DEBUG
        handler.TrustOverrideForUrl = (sender, url, trust) => true;
#endif
        return handler;
#else
        return null;
#endif
    }
}
