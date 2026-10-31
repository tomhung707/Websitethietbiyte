using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedEquipMobile.Models;
using MedEquipMobile.Services;
using MedEquipMobile.Views;

namespace MedEquipMobile.ViewModels;

// Trung tâm Bảo hành & Đổi trả: sản phẩm đã nhận cùng thời hạn còn lại (giống Warranty/Index trên web)
public partial class WarrantyCenterViewModel : BaseViewModel
{
    private readonly ApiService _apiService;

    public ObservableCollection<WarrantyItem> ConHanItems { get; } = new();
    public ObservableCollection<WarrantyItem> HetHanItems { get; } = new();

    [ObservableProperty] int soConHan;
    [ObservableProperty] int soDangXuLy;
    [ObservableProperty] int soHetHan;
    [ObservableProperty] bool isLoggedIn;
    [ObservableProperty] bool isEmpty;

    public WarrantyCenterViewModel(ApiService apiService)
    {
        _apiService = apiService;
        Title = "Bảo hành & Đổi trả";
    }

    [RelayCommand]
    async Task LoadAsync()
    {
        IsLoggedIn = !string.IsNullOrEmpty(Preferences.Get("AuthToken", string.Empty));
        if (!IsLoggedIn || IsBusy) return;
        try
        {
            IsBusy = true;
            var ds = await _apiService.GetWarrantyItemsAsync();
            ConHanItems.Clear();
            HetHanItems.Clear();
            foreach (var i in ds.Where(x => x.ConHan)) ConHanItems.Add(i);
            foreach (var i in ds.Where(x => !x.ConHan)) HetHanItems.Add(i);
            SoConHan = ConHanItems.Count;
            SoHetHan = HetHanItems.Count;
            SoDangXuLy = ds.Count(x => x.DangXuLy);
            IsEmpty = ds.Count == 0;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    async Task GuiYeuCauAsync(WarrantyItem item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync(nameof(WarrantyRequestPage), new Dictionary<string, object> { ["Item"] = item });
    }

    [RelayCommand]
    Task XemLichSuAsync() => Shell.Current.GoToAsync(nameof(WarrantyHistoryPage));

    [RelayCommand]
    Task XemQuyDinhAsync() => Shell.Current.GoToAsync(nameof(WarrantyPolicyPage));

    [RelayCommand]
    Task DangNhapAsync() => Shell.Current.GoToAsync("//ProfilePage");
}

// Form gửi yêu cầu đổi trả / bảo hành cho một sản phẩm
[QueryProperty(nameof(Item), "Item")]
public partial class WarrantyRequestViewModel : BaseViewModel
{
    private readonly ApiService _apiService;
    private const int SoFileToiDa = 5;

    [ObservableProperty] WarrantyItem item;
    [ObservableProperty] string selectedLoai;
    [ObservableProperty] string selectedVanDe;
    [ObservableProperty] string moTa;

    public ObservableCollection<string> LoaiOptions { get; } = new();
    public List<string> VanDeOptions { get; } = new()
    {
        "Sản phẩm bị lỗi kỹ thuật / Không hoạt động",
        "Bể vỡ, móp méo do vận chuyển",
        "Giao sai sản phẩm / Thiếu phụ kiện",
        "Lý do khác"
    };
    // Giá trị gửi lên API khớp với form trên WebClient
    private static readonly Dictionary<string, string> MaVanDe = new()
    {
        ["Sản phẩm bị lỗi kỹ thuật / Không hoạt động"] = "Lỗi kỹ thuật",
        ["Bể vỡ, móp méo do vận chuyển"] = "Bể vỡ",
        ["Giao sai sản phẩm / Thiếu phụ kiện"] = "Giao sai",
        ["Lý do khác"] = "Khác"
    };
    private const string LoaiBaoHanh = "Bảo hành (sửa chữa miễn phí)";
    private const string LoaiDoiTra = "Đổi trả (trong 15 ngày)";

    public ObservableCollection<FileResult> Files { get; } = new();
    public string FilesText => Files.Count == 0 ? "Chưa có tệp nào" : $"Đã chọn {Files.Count}/{SoFileToiDa} tệp";

    public WarrantyRequestViewModel(ApiService apiService)
    {
        _apiService = apiService;
        Title = "Gửi yêu cầu hỗ trợ";
        Files.CollectionChanged += (s, e) => OnPropertyChanged(nameof(FilesText));
    }

    partial void OnItemChanged(WarrantyItem value)
    {
        LoaiOptions.Clear();
        if (value == null) return;
        if (value.CoTheBaoHanh) LoaiOptions.Add(LoaiBaoHanh);
        if (value.CoTheDoiTra) LoaiOptions.Add(LoaiDoiTra);
        SelectedLoai = LoaiOptions.FirstOrDefault();
    }

    [RelayCommand]
    async Task ChonTepAsync()
    {
        try
        {
            var ds = await FilePicker.Default.PickMultipleAsync(new PickOptions
            {
                PickerTitle = "Chọn ảnh hoặc video minh chứng",
                FileTypes = FilePickerFileType.Images
            });
            foreach (var f in ds ?? Enumerable.Empty<FileResult>())
            {
                if (Files.Count >= SoFileToiDa) break;
                Files.Add(f);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PickFiles error: {ex.Message}");
        }
    }

    [RelayCommand]
    void XoaTep(FileResult f) => Files.Remove(f);

    [RelayCommand]
    async Task GuiAsync()
    {
        if (Item == null || IsBusy) return;
        if (string.IsNullOrEmpty(SelectedLoai) || string.IsNullOrEmpty(SelectedVanDe) || string.IsNullOrWhiteSpace(MoTa))
        {
            await Shell.Current.DisplayAlert("Thiếu thông tin", "Vui lòng chọn loại yêu cầu, vấn đề gặp phải và mô tả chi tiết.", "OK");
            return;
        }
        try
        {
            IsBusy = true;
            var loai = SelectedLoai == LoaiDoiTra ? "DoiTra" : "BaoHanh";
            var loi = await _apiService.SubmitWarrantyAsync(Item.OrderDetailId, loai, MaVanDe[SelectedVanDe], MoTa.Trim(), Files);
            if (loi == null)
            {
                await Shell.Current.DisplayAlert("Đã gửi yêu cầu", "MedEquip sẽ kiểm tra và phản hồi qua email. Bạn theo dõi tiến độ trong Lịch sử yêu cầu.", "OK");
                await Shell.Current.GoToAsync($"../{nameof(WarrantyHistoryPage)}");
            }
            else
            {
                await Shell.Current.DisplayAlert("Chưa gửi được", loi, "OK");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}

// Lịch sử các yêu cầu đã gửi
public partial class WarrantyHistoryViewModel : BaseViewModel
{
    private readonly ApiService _apiService;
    public ObservableCollection<WarrantyRequestItem> Requests { get; } = new();
    [ObservableProperty] bool isEmpty;

    public WarrantyHistoryViewModel(ApiService apiService)
    {
        _apiService = apiService;
        Title = "Lịch sử yêu cầu";
    }

    [RelayCommand]
    async Task LoadAsync()
    {
        if (IsBusy) return;
        try
        {
            IsBusy = true;
            var ds = await _apiService.GetWarrantyRequestsAsync();
            Requests.Clear();
            foreach (var r in ds) Requests.Add(r);
            IsEmpty = ds.Count == 0;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
