using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedEquipMobile.Models;
using MedEquipMobile.Services;
using MedEquipMobile.Views;

namespace MedEquipMobile.ViewModels;

public partial class OrdersViewModel : BaseViewModel
{
    private readonly ApiService _apiService;

    public ObservableCollection<Order> Orders { get; } = new();

    public OrdersViewModel(ApiService apiService)
    {
        _apiService = apiService;
        Title = "Đơn hàng của tôi";
    }

    [RelayCommand]
    async Task LoadOrdersAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            var orders = await _apiService.GetMyOrdersAsync();
            Orders.Clear();
            if (orders != null)
            {
                foreach (var o in orders)
                {
                    Orders.Add(o);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"LoadOrders error: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    async Task GoToOrderDetailAsync(Order order)
    {
        if (order == null) return;
        await Shell.Current.GoToAsync($"{nameof(OrderDetailPage)}?OrderId={order.OrderId}");
    }
}
