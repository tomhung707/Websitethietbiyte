using MedEquipMobile.ViewModels;

namespace MedEquipMobile.Views;

public partial class WarrantyRequestPage : ContentPage
{
    public WarrantyRequestPage(WarrantyRequestViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
