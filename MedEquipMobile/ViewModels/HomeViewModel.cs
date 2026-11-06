using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedEquipMobile.Models;
using MedEquipMobile.Services;
using MedEquipMobile.Views;

namespace MedEquipMobile.ViewModels;

public partial class HomeViewModel : BaseViewModel
{
    private readonly ApiService _apiService;
    private readonly CartService _cartService;

    // Gán cả danh sách một lần thay vì Clear + Add từng phần tử: lưới FlexLayout không ảo hoá
    // sẽ dựng lại bố cục sau mỗi lần Add, 50 sản phẩm làm Android treo (ANR)
    [ObservableProperty] ObservableCollection<Category> categories = new();
    [ObservableProperty] ObservableCollection<Product> recommendedProducts = new();
    [ObservableProperty] ObservableCollection<Product> latestProducts = new();

    // Hiện dần từng trang 10 sản phẩm: dựng cả 50 thẻ cùng lúc làm app khựng ~5 giây lúc mở trên Android
    private const int SoSanPhamMoiLan = 10;
    private List<Product> _tatCaSanPham = new();
    [ObservableProperty] bool conSanPham;
    [ObservableProperty] string xemThemText;

    private void HienSanPham(List<Product> ds)
    {
        _tatCaSanPham = ds;
        LatestProducts = new ObservableCollection<Product>(ds.Take(SoSanPhamMoiLan));
        CapNhatXemThem();
    }

    private void CapNhatXemThem()
    {
        var conLai = _tatCaSanPham.Count - LatestProducts.Count;
        ConSanPham = conLai > 0;
        XemThemText = $"Xem thêm sản phẩm (còn {conLai})";
    }

    [RelayCommand]
    void XemThem()
    {
        LatestProducts = new ObservableCollection<Product>(_tatCaSanPham.Take(LatestProducts.Count + SoSanPhamMoiLan));
        CapNhatXemThem();
    }

    [ObservableProperty]
    string searchText;

    [ObservableProperty]
    Category selectedCategory;

    [ObservableProperty]
    string productsHeading = "Sản phẩm mới nhất";

    // Khối "Ghé cửa hàng": chi nhánh chính lấy từ API, mặc định như trên web khi chưa tải được
    [ObservableProperty]
    ChiNhanh chiNhanhChinh = new() { TenChiNhanh = "MedEquip", DiaChi = "123 Đường Y Tế, Quận 1, TP.HCM", Sdt = "1900 1234" };

    [RelayCommand]
    Task XemQuyDinhAsync() => Shell.Current.GoToAsync(nameof(WarrantyPolicyPage));

    [RelayCommand]
    async Task GoiHotlineAsync()
    {
        try
        {
            if (PhoneDialer.Default.IsSupported) PhoneDialer.Default.Open(ChiNhanhChinh.Sdt.Replace(" ", ""));
            else await Application.Current.MainPage.DisplayAlert("Hotline", ChiNhanhChinh.Sdt, "OK");
        }
        catch { await Application.Current.MainPage.DisplayAlert("Hotline", ChiNhanhChinh.Sdt, "OK"); }
    }

    [RelayCommand]
    async Task ChiDuongAsync()
    {
        var url = "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(ChiNhanhChinh.DiaChi);
        await Launcher.Default.OpenAsync(url);
    }

    public HomeViewModel(ApiService apiService, CartService cartService)
    {
        _apiService = apiService;
        _cartService = cartService;
        Title = "MedEquip";
    }

    [RelayCommand]
    async Task SearchAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            var ketQua = await _apiService.GetProductsAsync(SearchText, SelectedCategory?.CategoryId);
            HienSanPham(ketQua);

            var dieuKien = new List<string>();
            if (!string.IsNullOrWhiteSpace(SearchText)) dieuKien.Add($"\"{SearchText.Trim()}\"");
            if (SelectedCategory != null) dieuKien.Add(SelectedCategory.Name);
            ProductsHeading = dieuKien.Count == 0
                ? "Sản phẩm mới nhất"
                : $"Kết quả cho {string.Join(" trong ", dieuKien)} ({ketQua.Count})";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // Bấm danh mục để lọc, bấm lại danh mục đang chọn để bỏ lọc
    [RelayCommand]
    async Task SelectCategoryAsync(Category category)
    {
        if (category == null) return;
        if (SelectedCategory != null) SelectedCategory.IsSelected = false;
        SelectedCategory = SelectedCategory == category ? null : category;
        if (SelectedCategory != null) SelectedCategory.IsSelected = true;
        await SearchAsync();
    }

    [RelayCommand]
    async Task LoadDataAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            
            // Khi chạy cùng lúc với Backend.API, app có thể mở trước khi API sẵn sàng → thử lại vài lần
            List<Category> cats = null;
            List<Product> latest = null;
            for (int lan = 0; lan < 5; lan++)
            {
                var catsTask = _apiService.GetCategoriesAsync();
                var latestTask = _apiService.GetLatestProductsAsync();
                await Task.WhenAll(catsTask, latestTask);
                cats = await catsTask;
                latest = await latestTask;
                if (latest.Count > 0) break;
                await Task.Delay(3000);
            }

            if (latest == null || latest.Count == 0)
            {
                await Application.Current.MainPage.DisplayAlert("Không tải được sản phẩm",
                    $"Không kết nối được máy chủ {Constants.BaseUrl}. Hãy chạy Backend.API trước rồi bấm \"Tìm\" để tải lại.", "OK");
            }


            Categories = new ObservableCollection<Category>(cats ?? new List<Category>());
            HienSanPham(latest ?? new List<Product>());

            var chiNhanh = (await _apiService.GetChiNhanhAsync()).FirstOrDefault();
            if (chiNhanh != null) ChiNhanhChinh = chiNhanh;

            int userId = Preferences.Get("UserId", 0);
            List<Product> recommended = null;
            if (userId > 0)
            {
                recommended = await _apiService.GetRecommendedProductsAsync(userId);
            }

            if (recommended == null || recommended.Count == 0)
            {
                recommended = _tatCaSanPham.Take(6).ToList();
            }

            RecommendedProducts = new ObservableCollection<Product>(recommended);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"LoadData error: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }
    
    [RelayCommand]
    async Task AddToCartAsync(Product product)
    {
        if (product == null) return;
        _cartService.AddToCart(product);
        _ = _apiService.RecordAddToCartAsync(product.ProductId);
        await Application.Current.MainPage.DisplayAlert("Thành công", $"Đã thêm \"{product.Name}\" vào giỏ hàng", "OK");
    }

    [RelayCommand]
    async Task GoToProductDetailAsync(Product product)
    {
        if (product == null) return;
        await Shell.Current.GoToAsync($"{nameof(ProductDetailPage)}?ProductId={product.ProductId}");
    }
}
