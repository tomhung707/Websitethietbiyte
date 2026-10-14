namespace MedEquipMobile;

public static class Constants
{
    // Use 10.0.2.2 to access localhost from Android emulator
    public static string BaseUrl = DeviceInfo.Platform == DevicePlatform.Android 
        ? "http://10.0.2.2:7000" 
        : "http://localhost:7000";
        
    public static string ApiUrl = $"{BaseUrl}/api";
}
