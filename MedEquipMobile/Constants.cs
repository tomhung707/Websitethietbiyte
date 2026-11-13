namespace MedEquipMobile;

public static class Constants
{
    // Use 10.0.2.2 to access localhost from Android emulator
    // shortcut: gọi API qua http tới máy dev, chỉ dùng cho demo; khi có máy chủ thật thì đổi sang địa chỉ https của máy chủ đó
    public static string BaseUrl = DeviceInfo.Platform == DevicePlatform.Android 
        ? "http://10.0.2.2:7000" 
        : "http://localhost:7000";
        
    public static string ApiUrl = $"{BaseUrl}/api";

    // Ảnh lưu trên API là đường dẫn tương đối (/images/...), ảnh ngoài là URL đầy đủ
    public static string AnhDayDu(string? duongDan)
    {
        if (string.IsNullOrWhiteSpace(duongDan)) return "no_image.png";
        if (duongDan.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return duongDan;
        return $"{BaseUrl.TrimEnd('/')}/{duongDan.TrimStart('/')}";
    }
}
