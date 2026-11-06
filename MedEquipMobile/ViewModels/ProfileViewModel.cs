using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedEquipMobile.Models;
using MedEquipMobile.Services;
using MedEquipMobile.Views;

namespace MedEquipMobile.ViewModels;

public partial class ProfileViewModel : BaseViewModel
{
    private readonly ApiService _apiService;

    [ObservableProperty]
    private bool isLoggedIn;

    [ObservableProperty]
    private bool isNotLoggedIn = true;

    [ObservableProperty]
    private string userEmail = string.Empty;

    [ObservableProperty]
    private string userName = string.Empty;

    [ObservableProperty]
    private string phone = string.Empty;

    [ObservableProperty]
    private string address = string.Empty;

    [ObservableProperty]
    private string roleName = "Khách hàng";

    [ObservableProperty]
    private int userId;

    [ObservableProperty]
    private string email = string.Empty;

    [ObservableProperty]
    private string password = string.Empty;

    [ObservableProperty]
    private int orderCount = 0;

    [ObservableProperty]
    private int loyaltyPoints = 250;

    public ProfileViewModel(ApiService apiService)
    {
        _apiService = apiService;
        Title = "Hồ sơ cá nhân";
        _ = CheckLoginStateAsync();
    }

    public async Task CheckLoginStateAsync()
    {
        var token = Preferences.Get("AuthToken", string.Empty);
        IsLoggedIn = !string.IsNullOrEmpty(token);
        IsNotLoggedIn = !IsLoggedIn;

        if (IsLoggedIn)
        {
            UserEmail = Preferences.Get("UserEmail", "admin1@medequip.vn");
            UserName = Preferences.Get("UserName", "Khách hàng");
            UserId = Preferences.Get("UserId", 0);

            // Fetch live profile off UI thread
            var profile = await Task.Run(() => _apiService.GetProfileAsync());
            if (profile != null)
            {
                UserName = string.IsNullOrEmpty(profile.HoTen) ? UserName : profile.HoTen;
                UserEmail = string.IsNullOrEmpty(profile.Email) ? UserEmail : profile.Email;
                Phone = string.IsNullOrEmpty(profile.SDT) ? "Chưa cập nhật SĐT" : profile.SDT;
                Address = string.IsNullOrEmpty(profile.SoNhaTenDuong) ? (profile.DiaChi ?? "Chưa cập nhật địa chỉ") : profile.SoNhaTenDuong;
                RoleName = profile.RoleName switch { "Admin" => "Quản trị viên", "NhanVienKho" => "Nhân viên kho", "NhanVienCSKH" => "Nhân viên CSKH", _ => "Khách hàng" };

                Preferences.Set("UserEmail", UserEmail);
                Preferences.Set("UserName", UserName);
            }

            // Fetch my orders count off UI thread
            var orders = await Task.Run(() => _apiService.GetMyOrdersAsync());
            OrderCount = orders != null ? orders.Count : 0;

            UnreadNotifications = await Task.Run(() => _apiService.GetUnreadNotificationCountAsync());
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnreadNotifications))]
    private int unreadNotifications;
    public bool HasUnreadNotifications => UnreadNotifications > 0;

    [RelayCommand]
    private Task GoToNotificationsAsync() => Shell.Current.GoToAsync(nameof(NotificationsPage));

    [RelayCommand]
    private void FillDemoAccount()
    {
        Email = "admin1@medequip.vn";
        Password = "123456";
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            await Application.Current.MainPage.DisplayAlert("Lỗi", "Vui lòng nhập Email và Mật khẩu", "OK");
            return;
        }

        if (IsBusy) return;

        try
        {
            IsBusy = true;
            
            // Execute login API off UI thread to avoid Android ANR
            var response = await Task.Run(() => _apiService.LoginAsync(new LoginRequest { Email = Email.Trim(), MatKhau = Password }));

            if (response != null && !string.IsNullOrEmpty(response.Token))
            {
                Preferences.Set("AuthToken", response.Token);
                Preferences.Set("UserId", response.UserId);
                Preferences.Set("UserEmail", response.Email ?? Email);
                Preferences.Set("UserName", response.HoTen ?? "Người dùng");

                await CheckLoginStateAsync();
                await Application.Current.MainPage.DisplayAlert("Thành công", $"Xin chào {UserName}!", "OK");
            }
            else
            {
                await Application.Current.MainPage.DisplayAlert("Đăng nhập thất bại", "Email hoặc mật khẩu không chính xác.\n(Vui lòng thử bấm 'Tài khoản mẫu')", "OK");
            }
        }
        catch (Exception ex)
        {
            await Application.Current.MainPage.DisplayAlert("Lỗi kết nối", $"Không thể kết nối API: {ex.Message}", "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task GoToWarrantyAsync() => Shell.Current.GoToAsync(nameof(WarrantyCenterPage));

    [RelayCommand]
    private Task GoToWarrantyPolicyAsync() => Shell.Current.GoToAsync(nameof(WarrantyPolicyPage));

    [RelayCommand]
    private async Task GoToRegisterAsync()
    {
        await Shell.Current.GoToAsync(nameof(RegisterPage));
    }

    [RelayCommand]
    private async Task GoToOrdersAsync()
    {
        await Shell.Current.GoToAsync("//OrdersPage");
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        bool confirm = await Application.Current.MainPage.DisplayAlert("Đăng xuất", "Bạn có chắc chắn muốn đăng xuất tài khoản?", "Đăng xuất", "Hủy");
        if (confirm)
        {
            _apiService.ClearToken();
            Email = string.Empty;
            Password = string.Empty;
            Phone = string.Empty;
            Address = string.Empty;
            await CheckLoginStateAsync();
        }
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        string oldPass = await Application.Current.MainPage.DisplayPromptAsync("Đổi mật khẩu", "Nhập mật khẩu hiện tại:", "Tiếp tục", "Hủy", placeholder: "Mật khẩu cũ");
        if (string.IsNullOrWhiteSpace(oldPass)) return;

        string newPass = await Application.Current.MainPage.DisplayPromptAsync("Đổi mật khẩu", "Nhập mật khẩu mới:", "Đổi mật khẩu", "Hủy", placeholder: "Mật khẩu mới (ít nhất 6 ký tự)");
        if (string.IsNullOrWhiteSpace(newPass)) return;

        IsBusy = true;
        bool success = await Task.Run(() => _apiService.ChangePasswordAsync(oldPass, newPass));
        IsBusy = false;

        if (success)
        {
            await Application.Current.MainPage.DisplayAlert("Thành công", "Mật khẩu đã được thay đổi thành công!", "OK");
        }
        else
        {
            await Application.Current.MainPage.DisplayAlert("Lỗi", "Mật khẩu cũ không chính xác hoặc không thể thay đổi.", "OK");
        }
    }
}
