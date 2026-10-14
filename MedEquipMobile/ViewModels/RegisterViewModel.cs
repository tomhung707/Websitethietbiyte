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

    public RegisterViewModel(ApiService apiService)
    {
        _apiService = apiService;
        Title = "Đăng ký";
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password) || string.IsNullOrWhiteSpace(Name))
        {
            await Application.Current.MainPage.DisplayAlert("Lỗi", "Vui lòng nhập đầy đủ thông tin", "OK");
            return;
        }

        if (IsBusy) return;

        try
        {
            IsBusy = true;
            var response = await _apiService.RegisterAsync(new RegisterRequest 
            { 
                HoTen = Name, 
                Email = Email.Trim(), 
                MatKhau = Password 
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
                await Application.Current.MainPage.DisplayAlert("Đăng ký thất bại", "Email đã tồn tại hoặc thông tin không hợp lệ.", "OK");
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
