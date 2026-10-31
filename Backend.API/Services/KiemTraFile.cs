namespace Backend.API.Services;

// Kiểm tra nội dung thật của file ảnh qua vài byte đầu (chữ ký file), không chỉ dựa vào đuôi file:
// đổi tên "virus.exe" thành "anh.jpg" sẽ bị chặn. Không nhận SVG vì SVG có thể chứa mã script.
public static class KiemTraFile
{
    public static readonly string[] DuoiAnh = { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp" };

    public static bool LaAnhThat(IFormFile file)
    {
        var dau = new byte[12];
        using var s = file.OpenReadStream();
        var n = s.Read(dau, 0, dau.Length);
        bool BatDau(params byte[] b) => n >= b.Length && dau.Take(b.Length).SequenceEqual(b);
        return BatDau(0xFF, 0xD8, 0xFF)                                    // JPEG
            || BatDau(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)      // PNG
            || BatDau(0x47, 0x49, 0x46, 0x38)                              // GIF
            || BatDau(0x42, 0x4D)                                          // BMP
            || (BatDau(0x52, 0x49, 0x46, 0x46) && n >= 12 && dau[8] == 0x57 && dau[9] == 0x45 && dau[10] == 0x42 && dau[11] == 0x50); // WEBP
    }
}
