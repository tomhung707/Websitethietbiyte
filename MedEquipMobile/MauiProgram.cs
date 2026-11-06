namespace MedEquipMobile;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				// Be Vietnam Pro: cùng phông với WebClient, dấu tiếng Việt hiển thị chuẩn
				fonts.AddFont("BeVietnamPro-Regular.ttf", "AppRegular");
				fonts.AddFont("BeVietnamPro-SemiBold.ttf", "AppSemibold");
				fonts.AddFont("BeVietnamPro-Bold.ttf", "AppBold");
				fonts.AddFont("materialdesignicons-webfont.ttf", "MaterialDesignIcons");
			});

		builder.Services.AddSingleton<MedEquipMobile.Services.ApiService>();
		builder.Services.AddSingleton<MedEquipMobile.Services.CartService>();

		builder.Services.AddTransient<MedEquipMobile.ViewModels.LoginViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.LoginPage>();

		builder.Services.AddTransient<MedEquipMobile.ViewModels.HomeViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.HomePage>();

		builder.Services.AddTransient<MedEquipMobile.ViewModels.CartViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.CartPage>();

		builder.Services.AddTransient<MedEquipMobile.ViewModels.OrdersViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.OrdersPage>();

		builder.Services.AddTransient<MedEquipMobile.ViewModels.ProductDetailViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.ProductDetailPage>();

		builder.Services.AddTransient<MedEquipMobile.ViewModels.RegisterViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.RegisterPage>();

		builder.Services.AddTransient<MedEquipMobile.ViewModels.ProfileViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.ProfilePage>();

		builder.Services.AddTransient<MedEquipMobile.ViewModels.WarrantyCenterViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.WarrantyCenterPage>();
		builder.Services.AddTransient<MedEquipMobile.ViewModels.WarrantyRequestViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.WarrantyRequestPage>();
		builder.Services.AddTransient<MedEquipMobile.ViewModels.WarrantyHistoryViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.WarrantyHistoryPage>();
		builder.Services.AddTransient<MedEquipMobile.Views.WarrantyPolicyPage>();

		builder.Services.AddTransient<MedEquipMobile.ViewModels.OrderDetailViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.OrderDetailPage>();

		builder.Services.AddTransient<MedEquipMobile.ViewModels.NotificationsViewModel>();
		builder.Services.AddTransient<MedEquipMobile.Views.NotificationsPage>();

		return builder.Build();
	}
}
