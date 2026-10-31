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

    public ObservableCollection<Category> Categories { get; } = new();
    public ObservableCollection<Product> RecommendedProducts { get; } = new();
    public ObservableCollection<Product> LatestProducts { get; } = new();

    [ObservableProperty]
    string searchText;

    [ObservableProperty]
    Category selectedCategory;

    [ObservableProperty]
    string productsHeading = "Sản phẩm mới nhất";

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
            LatestProducts.Clear();
            foreach (var p in ketQua) LatestProducts.Add(p);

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


            Categories.Clear();
            if (cats != null)
            {
                foreach (var c in cats) Categories.Add(c);
            }

            LatestProducts.Clear();
            if (latest != null)
            {
                foreach (var p in latest) LatestProducts.Add(p);
            }

            int userId = Preferences.Get("UserId", 0);
            List<Product> recommended = null;
            if (userId > 0)
            {
                recommended = await _apiService.GetRecommendedProductsAsync(userId);
            }

            if (recommended == null || recommended.Count == 0)
            {
                recommended = LatestProducts.Take(6).ToList();
            }

            RecommendedProducts.Clear();
            foreach (var p in recommended) RecommendedProducts.Add(p);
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
        await Application.Current.MainPage.DisplayAlert("Thành công", $"Đã thêm \"{product.Name}\" vào giỏ hàng", "OK");
    }

    [RelayCommand]
    async Task GoToProductDetailAsync(Product product)
    {
        if (product == null) return;
        await Shell.Current.GoToAsync($"{nameof(ProductDetailPage)}?ProductId={product.ProductId}");
    }
}
