using MedEquipMobile.Models;
using MedEquipMobile.Services;

namespace MedEquipMobile.ViewModels;

[QueryProperty(nameof(ProductId), "ProductId")]
public class ProductDetailViewModel : BaseViewModel
{
    private readonly ApiService _apiService;
    private readonly CartService _cartService;
    private int _productId;
    private ProductDetail _product;

    public int ProductId
    {
        get => _productId;
        set { _productId = value; LoadProductDetail(); }
    }

    public ProductDetail Product
    {
        get => _product;
        set
        {
            _product = value;
            OnPropertyChanged();
            SelectedImage = value?.MainImageUrl;
        }
    }

    // Ảnh đang hiển thị lớn; bấm ảnh nhỏ bên dưới để đổi
    private string _selectedImage;
    public string SelectedImage
    {
        get => _selectedImage;
        set { _selectedImage = value; OnPropertyChanged(); }
    }

    public Command AddToCartCommand { get; }
    public Command<string> SelectImageCommand { get; }

    public ProductDetailViewModel(ApiService apiService, CartService cartService)
    {
        _apiService = apiService;
        _cartService = cartService;
        Title = "Chi tiết sản phẩm";
        AddToCartCommand = new Command(OnAddToCart);
        SelectImageCommand = new Command<string>(url => SelectedImage = url);
    }

    private async void LoadProductDetail()
    {
        if (IsBusy) return;
        IsBusy = true;
        
        try
        {
            Product = await _apiService.GetProductDetailAsync(ProductId);
            Title = Product?.Name ?? "Chi tiết sản phẩm";
            if (Product != null)
            {
                _ = _apiService.RecordProductViewAsync(ProductId);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async void OnAddToCart()
    {
        if (Product == null) return;
        _cartService.AddToCart(Product);
        _ = _apiService.RecordAddToCartAsync(ProductId);
        await Shell.Current.DisplayAlert("Thành công", "Đã thêm sản phẩm vào giỏ hàng!", "OK");
    }
}
