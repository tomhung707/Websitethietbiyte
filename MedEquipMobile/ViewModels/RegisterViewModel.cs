using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedEquipMobile.Models;
using MedEquipMobile.Services;

namespace MedEquipMobile.ViewModels;

public partial class RegisterViewModel : BaseViewModel
{
    private readonly ApiService _apiService;

    [ObservableProperty]
    private string email = string.Empty;

    [ObservableProperty]
    private string password = string.Empty;

    [ObservableProperty]
    private string name = string.Empty;

    [ObservableProperty]
    private string otp = string.Empty;

    public RegisterViewModel(ApiService apiService)
    {
        _apiService = apiService;
        Title = "Đăng ký";
    }

    // Bước 1: gửi mã OTP về email đã nhập
    [RelayCommand]
    private async Task GuiOtpAsync()
    {
        if (string.IsNullOrWhiteSpace(Email))
        {
            await Application.Current.MainPage.DisplayAlert("Lỗi", "Vui lòng nhập email trước khi lấy mã OTP", "OK");
            return;
        }
        if (IsBusy) return;
        try
        {
            IsBusy = true;
            var (thanhCong, thongBao) = await _apiService.GuiOtpDangKyAsync(Email.Trim());
            await Application.Current.MainPage.DisplayAlert(thanhCong ? "Đã gửi mã" : "Thông báo", thongBao, "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    // Bước 2: đăng ký kèm mã OTP
    [RelayCommand]
    private async Task RegisterAsync()
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password) || string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(Otp))
        {
            await Application.Current.MainPage.DisplayAlert("Lỗi", "Vui lòng nhập đầy đủ họ tên, email, mã OTP và mật khẩu", "OK");
            return;
        }

        // Cùng quy tắc với API: 8–100 ký tự, ít nhất 1 chữ hoa, 1 chữ số, 1 ký tự đặc biệt, không khoảng trắng
        if (Password.Length < 8 || Password.Length > 100 || !Password.Any(char.IsUpper) || !Password.Any(char.IsDigit)
            || !Password.Any(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c)) || Password.Any(char.IsWhiteSpace))
        {
            await Application.Current.MainPage.DisplayAlert("Mật khẩu chưa hợp lệ",
                "Mật khẩu phải có:\n• Từ 8 ký tự trở lên\n• Ít nhất 1 chữ in hoa\n• Ít nhất 1 chữ số\n• Ít nhất 1 ký tự đặc biệt (! @ # $ ...)\n• Không chứa khoảng trắng", "OK");
            return;
        }

        if (IsBusy) return;

        try
        {
            IsBusy = true;
            var (response, thongBao) = await _apiService.RegisterAsync(new RegisterRequest
            {
                HoTen = Name,
                Email = Email.Trim(),
                MatKhau = Password,
                Otp = Otp.Trim()
            });

            if (response != null && !string.IsNullOrEmpty(response.Token))
            {
                Preferences.Set("AuthToken", response.Token);
                Preferences.Set("UserId", response.UserId);
                Preferences.Set("UserEmail", response.Email ?? Email);
                Preferences.Set("UserName", response.HoTen ?? Name);

                await Application.Current.MainPage.DisplayAlert("Thành công", "Đăng ký tài khoản thành công!", "OK");
                await Shell.Current.GoToAsync("..");
            }
            else
            {
                await Application.Current.MainPage.DisplayAlert("Đăng ký thất bại", thongBao, "OK");
            }
        }
        catch (Exception ex)
        {
            await Application.Current.MainPage.DisplayAlert("Lỗi", $"Không thể đăng ký: {ex.Message}", "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }
}
