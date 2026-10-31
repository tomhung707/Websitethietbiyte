using System.Globalization;

namespace MedEquipMobile.Converters;

// Hai giá trị bằng nhau -> true (dùng tô viền ảnh nhỏ đang được chọn ở trang chi tiết)
public class BangNhauConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        => values.Length == 2 && values[0] != null && Equals(values[0], values[1]);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

// true <-> false (hiện khối "chưa đăng nhập" khi IsLoggedIn = false)
public class DaoBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b && !b;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b && !b;
}

// Số > 0 -> true (ẩn tiêu đề nhóm khi nhóm rỗng)
public class CoGiaTriConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is int n && n > 0;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
