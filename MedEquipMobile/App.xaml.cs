namespace MedEquipMobile;

public partial class App : Application
{
	public App()
	{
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
