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

    public async Task<AuthResponse> RegisterAsync(RegisterRequest req)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("Auth/register", req);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<AuthResponse>();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Register error: {ex.Message}");
        }
        return null;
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

    public async Task<List<Product>> GetLatestProductsAsync()
    {
        try 
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var res = await _httpClient.GetAsync("Products?pageSize=50");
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

    public async Task<bool> PlaceOrderAsync(OrderCreateDto req)
    {
        try
        {
            var savedToken = Preferences.Get("AuthToken", string.Empty);
            if (!string.IsNullOrEmpty(savedToken))
            {
                SetToken(savedToken);
            }

            var res = await _httpClient.PostAsJsonAsync("Orders", req);
            return res.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PlaceOrder error: {ex.Message}");
            return false;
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
        handler.ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true;
        return handler;
#elif IOS
        var handler = new NSUrlSessionHandler
        {
            TrustOverrideForUrl = (sender, url, trust) => true
        };
        return handler;
#else
        return null;
#endif
    }
}
