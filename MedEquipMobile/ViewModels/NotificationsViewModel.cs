using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedEquipMobile.Models;
using MedEquipMobile.Services;
using MedEquipMobile.Views;

namespace MedEquipMobile.ViewModels;

public partial class NotificationsViewModel : BaseViewModel
{
    private readonly ApiService _apiService;
    public ObservableCollection<NotificationItem> Items { get; } = new();
    [ObservableProperty] bool isEmpty;

    public NotificationsViewModel(ApiService apiService)
    {
        _apiService = apiService;
        Title = "Thông báo";
    }

    [RelayCommand]
    async Task LoadAsync()
    {
        if (IsBusy) return;
        try
        {
            IsBusy = true;
            var ds = await _apiService.GetNotificationsAsync();
            Items.Clear();
            foreach (var n in ds) Items.Add(n);
            IsEmpty = ds.Count == 0;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    async Task MarkAllReadAsync()
    {
        await _apiService.MarkAllNotificationsReadAsync();
        await LoadAsync();
    }

    // Bấm vào thông báo: đánh dấu đã đọc rồi mở chi tiết đơn hàng liên quan
    [RelayCommand]
    async Task OpenAsync(NotificationItem item)
    {
        if (item == null) return;
        if (!item.DaDoc) await _apiService.MarkNotificationReadAsync(item.NotificationId);
        if (item.OrderId.HasValue)
            await Shell.Current.GoToAsync($"{nameof(OrderDetailPage)}?OrderId={item.OrderId.Value}");
        else
            await LoadAsync();
    }
}
