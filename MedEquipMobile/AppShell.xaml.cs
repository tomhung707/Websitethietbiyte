namespace MedEquipMobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute(nameof(Views.LoginPage), typeof(Views.LoginPage));
        Routing.RegisterRoute(nameof(Views.ProductDetailPage), typeof(Views.ProductDetailPage));
        Routing.RegisterRoute(nameof(Views.OrderDetailPage), typeof(Views.OrderDetailPage));
        Routing.RegisterRoute(nameof(Views.RegisterPage), typeof(Views.RegisterPage));
        Routing.RegisterRoute(nameof(Views.WarrantyCenterPage), typeof(Views.WarrantyCenterPage));
        Routing.RegisterRoute(nameof(Views.WarrantyRequestPage), typeof(Views.WarrantyRequestPage));
        Routing.RegisterRoute(nameof(Views.WarrantyHistoryPage), typeof(Views.WarrantyHistoryPage));
        Routing.RegisterRoute(nameof(Views.WarrantyPolicyPage), typeof(Views.WarrantyPolicyPage));
        Routing.RegisterRoute(nameof(Views.NotificationsPage), typeof(Views.NotificationsPage));

        // Hỏi API mỗi 30 giây khi app đang mở; có thông báo mới thì hiện hộp thoại ngay trong app
        Dispatcher.StartTimer(TimeSpan.FromSeconds(30), () =>
        {
            _ = KiemTraThongBaoMoiAsync();
            return true;
        });

#if WINDOWS
        Navigated += (s, e) => GanSuKienBamTab();
#endif
    }

    // Số thông báo chưa đọc lần kiểm tra trước (-1 = chưa kiểm tra lần nào, lần đầu không bật hộp thoại)
    private int _soChuaDocTruoc = -1;
    private bool _dangKiemTra;

    private async Task KiemTraThongBaoMoiAsync()
    {
        if (_dangKiemTra || string.IsNullOrEmpty(Preferences.Get("AuthToken", string.Empty))) return;
        var api = IPlatformApplication.Current?.Services.GetService<Services.ApiService>();
        if (api == null) return;
        try
        {
            _dangKiemTra = true;
            var soChuaDoc = await api.GetUnreadNotificationCountAsync();
            if (_soChuaDocTruoc >= 0 && soChuaDoc > _soChuaDocTruoc)
            {
                var moiNhat = (await api.GetNotificationsAsync()).FirstOrDefault(n => !n.DaDoc);
                if (moiNhat != null)
                {
                    var xem = await DisplayAlert(moiNhat.TieuDe, moiNhat.NoiDung, "Xem", "Đóng");
                    if (xem) await GoToAsync(nameof(Views.NotificationsPage));
                }
            }
            _soChuaDocTruoc = soChuaDoc;
        }
        finally
        {
            _dangKiemTra = false;
        }
    }

#if WINDOWS
    // Trên Windows, bấm lại tab đang chọn (vd. "Trang chủ" khi đang xem chi tiết sản phẩm)
    // không tự quay về trang gốc như Android/iOS → tự bắt sự kiện bấm tab và PopToRoot
    private readonly HashSet<Microsoft.UI.Xaml.Controls.NavigationView> _daGan = new();

    private void GanSuKienBamTab()
    {
        if (Window?.Handler?.PlatformView is not Microsoft.UI.Xaml.Window win || win.Content == null) return;

        foreach (var nav in TimNavigationView(win.Content))
        {
            if (!_daGan.Add(nav)) continue;
            nav.ItemInvoked += async (s, e) =>
            {
                var vm = e.InvokedItemContainer?.DataContext;
                var data = vm?.GetType().GetProperty("Data")?.GetValue(vm);
                var section = CurrentItem?.CurrentItem;
                if (data != null && data == section && section.Navigation.NavigationStack.Count > 1)
                {
                    await section.Navigation.PopToRootAsync();
                }
            };
        }
    }

    private static IEnumerable<Microsoft.UI.Xaml.Controls.NavigationView> TimNavigationView(Microsoft.UI.Xaml.DependencyObject goc)
    {
        if (goc is Microsoft.UI.Xaml.Controls.NavigationView nav) yield return nav;
        int n = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(goc);
        for (int i = 0; i < n; i++)
        {
            foreach (var con in TimNavigationView(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(goc, i)))
                yield return con;
        }
    }
#endif
}
