using MedEquipMobile.ViewModels;

namespace MedEquipMobile.Views;

public partial class WarrantyHistoryPage : ContentPage
{
    private readonly WarrantyHistoryViewModel _viewModel;

    public WarrantyHistoryPage(WarrantyHistoryViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }
}
