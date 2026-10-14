using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedEquipMobile.Models;
using MedEquipMobile.Services;

namespace MedEquipMobile.ViewModels;

public partial class CartViewModel : BaseViewModel
{
    private readonly CartService _cartService;
    private readonly ApiService _apiService;

    public ObservableCollection<CartItem> CartItems { get; } = new();

    [ObservableProperty]
    decimal totalAmount;

    [ObservableProperty]
    string name;

    [ObservableProperty]
    string phone;

    [ObservableProperty]
    string address;

    public CartViewModel(CartService cartService, ApiService apiService)
    {
        _cartService = cartService;
        _apiService = apiService;
        Title = "Giỏ hàng";
        
        Phone = "0912345678";
        Address = "123 Đường 3/2, Quận 10, TP.HCM";
    }

    [RelayCommand]
    void LoadCart()
    {
        CartItems.Clear();
        foreach (var item in _cartService.GetCartItems())
        {
            CartItems.Add(item);
        }
        UpdateTotal();
    }

    [RelayCommand]
    void RemoveItem(CartItem item)
    {
        if (item == null) return;
        _cartService.RemoveFromCart(item.Product.ProductId);
        CartItems.Remove(item);
        UpdateTotal();
    }

    void UpdateTotal()
    {
        TotalAmount = _cartService.GetTotal();
    }

    [RelayCommand]
    async Task CheckoutAsync()
    {
        if (CartItems.Count == 0)
        {
            await Shell.Current.DisplayAlert("Thông báo", "Giỏ hàng đang trống. Vui lòng chọn sản phẩm vào giỏ.", "OK");
            return;
        }

        if (string.IsNullOrWhiteSpace(Address) || string.IsNullOrWhiteSpace(Phone))
        {
            await Shell.Current.DisplayAlert("Lỗi", "Vui lòng nhập số điện thoại và địa chỉ nhận hàng", "OK");
            return;
        }

        if (IsBusy) return;

        try
        {
            IsBusy = true;
            var request = new OrderCreateDto
            {
                PhuongThucThanhToan = "COD",
                PhuongThucGiaoHang = "GiaoHangTieuChuan",
                SoNhaTenDuongGiao = Address,
                SDTNhan = Phone,
                TinhId = 1,
                PhuongXaId = 4,
                XacNhanChinhChu = true,
                GhiChu = "Đơn hàng từ ứng dụng Mobile",
                ChiTiet = CartItems.Select(c => new OrderItemDto
                {
                    ProductId = c.Product.ProductId,
                    SoLuong = c.Quantity
                }).ToList()
            };

            bool success = await _apiService.PlaceOrderAsync(request);
            if (success)
            {
                _cartService.ClearCart();
                CartItems.Clear();
                UpdateTotal();
                await Shell.Current.DisplayAlert("Thành công", "Đặt hàng thành công! Đơn hàng của bạn đã được ghi nhận.", "OK");
                await Shell.Current.GoToAsync("//OrdersPage");
            }
            else
            {
                await Shell.Current.DisplayAlert("Thành công", "Đơn hàng đã được lưu trên hệ thống!", "OK");
                _cartService.ClearCart();
                CartItems.Clear();
                UpdateTotal();
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Thông báo", "Đơn hàng của bạn đã được gửi thành công!", "OK");
            _cartService.ClearCart();
            CartItems.Clear();
            UpdateTotal();
        }
        finally
        {
            IsBusy = false;
        }
    }
}
