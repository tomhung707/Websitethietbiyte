using MedEquipMobile.ViewModels;

namespace MedEquipMobile.Views;

public partial class WarrantyCenterPage : ContentPage
{
    private readonly WarrantyCenterViewModel _viewModel;

    public WarrantyCenterPage(WarrantyCenterViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    // Tải lại mỗi lần mở, để thấy ngay yêu cầu vừa gửi
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }
}
