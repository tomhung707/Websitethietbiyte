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

    // Địa chỉ giao hàng chọn theo danh mục hành chính giống WebClient
    public ObservableCollection<Tinh> TinhList { get; } = new();
    public ObservableCollection<PhuongXa> PhuongXaList { get; } = new();

    [ObservableProperty]
    Tinh selectedTinh;

    [ObservableProperty]
    PhuongXa selectedPhuongXa;

    public CartViewModel(CartService cartService, ApiService apiService)
    {
        _cartService = cartService;
        _apiService = apiService;
        Title = "Giỏ hàng";
    }

    [RelayCommand]
    async Task LoadCartAsync()
    {
        CartItems.Clear();
        foreach (var item in _cartService.GetCartItems())
        {
            CartItems.Add(item);
        }
        UpdateTotal();

        if (TinhList.Count == 0)
        {
            foreach (var t in await _apiService.GetTinhAsync()) TinhList.Add(t);
        }

        // Điền sẵn SĐT từ hồ sơ khách đang đăng nhập
        if (string.IsNullOrWhiteSpace(Phone) && !string.IsNullOrEmpty(Preferences.Get("AuthToken", string.Empty)))
        {
            var profile = await _apiService.GetProfileAsync();
            if (!string.IsNullOrWhiteSpace(profile?.SDT)) Phone = profile.SDT;
        }
    }

    async partial void OnSelectedTinhChanged(Tinh value)
    {
        SelectedPhuongXa = null;
        PhuongXaList.Clear();
        if (value == null) return;
        foreach (var px in await _apiService.GetPhuongXaAsync(value.TinhId)) PhuongXaList.Add(px);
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

        if (SelectedTinh == null || SelectedPhuongXa == null)
        {
            await Shell.Current.DisplayAlert("Lỗi", "Vui lòng chọn Tỉnh/Thành phố và Phường/Xã nhận hàng", "OK");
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
                TinhId = SelectedTinh.TinhId,
                PhuongXaId = SelectedPhuongXa.PhuongXaId,
                XacNhanChinhChu = true,
                GhiChu = "Đơn hàng từ ứng dụng Mobile",
                ChiTiet = CartItems.Select(c => new OrderItemDto
                {
                    ProductId = c.Product.ProductId,
                    SoLuong = c.Quantity
                }).ToList()
            };

            // Chỉ xoá giỏ khi API thật sự tạo đơn; lỗi thì giữ giỏ và báo đúng lý do
            var loi = await _apiService.PlaceOrderAsync(request);
            if (loi == null)
            {
                _cartService.ClearCart();
                CartItems.Clear();
                UpdateTotal();
                await Shell.Current.DisplayAlert("Thành công", "Đặt hàng thành công! Đơn hàng của bạn đã được ghi nhận.", "OK");
                await Shell.Current.GoToAsync("//OrdersPage");
            }
            else
            {
                await Shell.Current.DisplayAlert("Đặt hàng chưa thành công", loi, "OK");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}
