namespace MedEquipMobile;

public partial class App : Application
{
	public App()
	{
		// Số tiền hiển thị kiểu Việt Nam (3.490.000 đ), không phụ thuộc ngôn ngữ của điện thoại
		var vanHoa = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.InvariantCulture.Clone();
		vanHoa.NumberFormat.NumberGroupSeparator = ".";
		System.Globalization.CultureInfo.DefaultThreadCurrentCulture = vanHoa;
		System.Globalization.CultureInfo.CurrentCulture = vanHoa;

		InitializeComponent();

		MainPage = new AppShell();
	}

	protected override Window CreateWindow(IActivationState activationState)
	{
		var window = base.CreateWindow(activationState);

#if WINDOWS
		window.Width = 420;
		window.Height = 800;
#endif

		return window;
	}
}
