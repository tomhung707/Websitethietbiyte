# HƯỚNG DẪN CHẠY PROJECT TỔNG HỢP - HỆ SINH THÁI MEDEQUIP (KLCN106)

Hệ thống bao gồm 4 thành phần chính, tất cả nằm chung trong Solution `MedEquip.sln`:
1. **Backend.API** — ASP.NET Core Web API (.NET 8) xử lý logic và DB — chạy cổng `https://localhost:7001`
2. **WebAdmin** — Website quản trị (dành cho Admin, Nhân viên)
3. **WebClient** — Website bán hàng (dành cho Khách hàng)
4. **MedEquipMobile** — Ứng dụng điện thoại (.NET MAUI) (dành cho Khách hàng)

---

## PHẦN 1: CÀI ĐẶT MÔI TRƯỜNG & DATABASE

### Bước 0: Tải code về (quan trọng với Windows)
```
git clone https://github.com/tomhung707/Websitethietbiyte.git C:\MedEquip
```
- **Hãy clone vào thư mục có đường dẫn ngắn** như `C:\MedEquip` (dưới ~60 ký tự). Thư mục ảnh sản phẩm có đường dẫn dài tới ~195 ký tự; nếu thư mục cha quá sâu (vd. `Documents\...\đồ án\...`) Windows sẽ báo lỗi **`Filename too long`** và clone thất bại giữa chừng.
- Nếu buộc phải để ở thư mục sâu, bật hỗ trợ đường dẫn dài **trước khi clone**: `git config --global core.longpaths true`.
- Nếu lỡ clone lỗi giữa chừng, chạy `git restore --source=HEAD :/` sau khi bật `core.longpaths`.

### Bước 1: Công cụ cần thiết
1. **Visual Studio 2022** (cài sẵn workload *ASP.NET and web development* và *.NET Multi-platform App UI development*).
2. **SQL Server** (Express hoặc Developer) và SQL Server Management Studio (SSMS).
3. Máy ảo Android (Cài qua *Android Device Manager* trong Visual Studio).

### Bước 2: Tạo Database
1. Mở SSMS, kết nối vào SQL Server (thường là `.\SQLEXPRESS` hoặc `localhost`).
2. Mở file `Database/CreateDatabase.sql` bằng SSMS và nhấn **F5 (Execute)**.
3. Script sẽ tự tạo database tên `WebsiteTrangThietBiYTe`, tạo 25 bảng và chèn sẵn dữ liệu mẫu (80 sản phẩm, danh mục, đơn hàng, người dùng, địa chỉ hành chính...).
4. Nếu máy bạn **đã có** database `WebsiteTrangThietBiYTe` từ trước thì script sẽ không tạo lại bảng. Muốn lấy dữ liệu mới nhất: xoá database cũ trong SSMS rồi chạy lại script. Nếu chỉ thiếu bảng/cột mới thì không cần xoá — `Backend.API` tự bổ sung khi khởi động.

### Bước 3: Cấu hình kết nối Database trong Project
1. Mở file `MedEquip.sln` bằng Visual Studio 2022.
2. **Không sửa** `Backend.API/appsettings.json` (file chung của cả nhóm). Thay vào đó, copy file `Backend.API/appsettings.Local.example.json` thành `Backend.API/appsettings.Local.json` rồi sửa `DefaultConnection` cho khớp SQL Server của máy bạn. File `appsettings.Local.json` đã được `.gitignore`, nên mỗi người giữ cấu hình riêng mà không ghi đè của nhau khi push/pull.
   - *Ví dụ:* SQL Express: `Server=.\SQLEXPRESS;Database=WebsiteTrangThietBiYTe;Trusted_Connection=True;TrustServerCertificate=True;`
   - *Ví dụ:* Dùng tài khoản sa: `Server=TEN-MAY;Database=WebsiteTrangThietBiYTe;User Id=sa;Password=...;TrustServerCertificate=True;`
   - Khoá ký token đăng nhập không còn nằm trong `appsettings.json`. Lần chạy đầu, `Backend.API` tự sinh khoá riêng cho máy bạn vào file `Backend.API/jwt.key` (đã `.gitignore`), không cần làm gì thêm. Sau khi pull bản này, mọi người chỉ cần đăng nhập lại một lần.
   - Muốn gửi email thông báo bảo hành thì thêm vào cùng file: `"EmailSettings": { "SenderEmail": "...@gmail.com", "SenderPassword": "<App Password>" }`.
3. Khi `Backend.API` khởi động, hệ thống **tự bổ sung các bảng/cột còn thiếu** (bảo hành, địa chỉ, ngày giao...) nếu database của bạn được tạo từ bản script cũ, nên không cần tạo lại database sau mỗi lần pull code.

---

## PHẦN 2: HƯỚNG DẪN CHẠY TOÀN BỘ HỆ THỐNG (WEB + APP)

Để test đồng bộ toàn bộ luồng (Ví dụ: Khách mua hàng trên App Mobile -> Quản lý vào Web Admin thấy đơn hàng mới), hãy chạy theo cách tối ưu nhất sau đây:

### Cách nhanh: chạy tất cả bằng 1 nút (Visual Studio 2022 bản 17.11 trở lên)
Trên thanh công cụ, xổ ô chọn Startup Project → chọn **`Chạy toàn bộ (API + Web + App Windows)`** → nhấn **F5**. Visual Studio sẽ mở API, WebAdmin (`https://localhost:7002`), WebClient (`https://localhost:7004`) và app MedEquipMobile chạy dạng cửa sổ Windows.
- App tự thử lại trong ~15 giây nếu API chưa khởi động xong. Nếu vẫn báo *"Không tải được sản phẩm"*, đợi trang Swagger của API mở ra rồi bấm nút **Tìm** trên app để tải lại.
- Không thấy hồ sơ này (VS bản cũ) thì làm theo Bước 1 và Bước 2 bên dưới.

### Bước 1: Chạy 3 hệ thống Web (Chạy ngầm)
Bạn cần chạy API lên trước để các hệ thống khác có dữ liệu.
1. Ở cột **Solution Explorer** bên phải, nhấp chuột phải vào project **`Backend.API`** -> chọn **Debug** -> **Start Without Debugging** (hoặc nhấn `Ctrl + F5`). (Trang API Swagger sẽ mở ra, cứ để đó).
2. Làm tương tự với **`WebAdmin`**: Chuột phải -> **Debug** -> **Start Without Debugging**.
3. Làm tương tự với **`WebClient`**: Chuột phải -> **Debug** -> **Start Without Debugging**.
*(Lúc này, toàn bộ Backend và 2 trang Web đã chạy sẵn sàng mà không làm nặng máy)*

### Bước 2: Chạy App Mobile (.NET MAUI)
1. Chuột phải vào project **`MedEquipMobile`** -> Chọn **Set as Startup Project** (để tên project in đậm).
2. Trên thanh công cụ ở trên cùng, xổ mục thiết bị chạy (Run dropdown) -> Chọn **Windows Machine** (chạy app ngay trên máy tính, không cần máy ảo), hoặc **Android Emulators** -> Chọn máy ảo Android của bạn (VD: `Pixel 5 - API 34`).
3. Nhấn **F5** (hoặc nút Run màu xanh). 
4. Đợi Visual Studio cài app vào máy ảo và mở lên (lần chạy đầu tiên sẽ mất 1-3 phút).

---

## PHẦN 3: HƯỚNG DẪN TEST & TÀI KHOẢN DEMO

**Mật khẩu dùng chung cho mọi tài khoản là:** `123456`

### 1. Luồng App Mobile & Web Bán Hàng (Khách hàng)
- **Tài khoản Demo:** `khachhang1@gmail.com` / `123456`
- **Các bước Test:**
  1. Đăng nhập vào App hoặc WebClient.
  2. Xem các sản phẩm gợi ý tự động, xem chi tiết cấu hình sản phẩm.
  3. Bấm **Mua/Thêm vào giỏ hàng** -> Chuyển sang Tab Giỏ Hàng -> Xác nhận đặt hàng.
  4. Vào phần **Đơn hàng** để xem lại đơn vừa đặt.

### 2. Luồng Web Quản Trị (Admin)
- **Tài khoản Demo:** `admin1@medequip.vn` / `123456` (nhân viên kho: `khonv1@medequip.vn`, nhân viên CSKH: `cskh1@medequip.vn`)
- **Các bước Test:**
  1. Đăng nhập vào hệ thống quản trị WebAdmin.
  2. Vào phần **Đơn hàng**: Sẽ thấy đơn hàng bạn vừa đặt từ App Mobile / WebClient xuất hiện. Tiến hành **Duyệt đơn**.
  3. Vào phần **Sản phẩm**: Thử sửa mô tả, thêm mới sản phẩm. Ngay lập tức App/WebClient sẽ cập nhật.
  4. Xem bảng điều khiển (Dashboard): doanh thu so với kỳ trước, top sản phẩm, doanh thu từng sản phẩm, các việc cần xử lý.

### 3. Luồng Chăm sóc khách hàng (CSKH)
- **Tài khoản:** nhân viên CSKH `cskh1@medequip.vn` / `123456` (Admin cũng dùng được). Nhân viên kho không thấy các mục này.
- **Các bước Test:**
  1. **Khách hàng** (menu admin): xem khách theo nhóm VIP / Thân thiết / Khách mới / Khách thường và cờ Sắp rời bỏ / Cần chú ý. Bấm **Hồ sơ** để xem hồ sơ 360° (chi tiêu, sản phẩm hay mua, bảo hành, đánh giá, phiếu hỗ trợ) và thêm **ghi chú nội bộ**.
  2. **Phiếu hỗ trợ:** đăng nhập WebClient bằng tài khoản khách → menu tài khoản → **Hỗ trợ của tôi** → gửi yêu cầu (hoặc bấm *Cần hỗ trợ về đơn này?* trong chi tiết đơn hàng).
  3. Đăng nhập WebAdmin bằng tài khoản CSKH → **Hỗ trợ KH** → mở phiếu → **Nhận xử lý** → trả lời (chọn trạng thái sau khi gửi). Khách thấy câu trả lời ngay trong trang hội thoại.
  4. **Cần chăm sóc** (menu admin): danh sách việc tự động (chưa đánh giá, sắp hết bảo hành, gợi ý mua lại vật tư, khách sắp rời bỏ). Bấm **Đã liên hệ** (ghi kết quả → lưu vào ghi chú nội bộ), **Gửi email nhắc** hoặc **Bỏ qua**.
- **Email thông báo** (trả lời phiếu, nhắc chăm sóc, bảo hành) chỉ gửi được khi đã cấu hình `EmailSettings` trong `Backend.API/appsettings.Local.json` (Gmail + App Password). Chưa cấu hình thì hệ thống vẫn chạy bình thường, chỉ bỏ qua bước gửi email.
- Quy tắc phân nhóm khách nằm ở `Backend.API/Models/CustomerSegment.cs`, ngưỡng việc cần chăm sóc ở `Backend.API/Services/CareService.cs` — muốn đổi ngưỡng thì sửa tại đó.

---

## LƯU Ý KHI LÀM VIỆC NHÓM (ĐỂ MÁY NÀO CŨNG CHẠY GIỐNG NHAU)

- Ảnh do admin/khách tải lên (sản phẩm, sự kiện, đánh giá, bảo hành) đều được `Backend.API` lưu vào `Backend.API/wwwroot/images/...` và `Backend.API/wwwroot/uploads/...`. Sau khi thêm sản phẩm/ảnh mới mà muốn máy khác cũng thấy, hãy **commit cả các file ảnh mới trong thư mục này**.
- Dữ liệu (sản phẩm, đơn hàng...) nằm trong SQL Server của từng máy, không tự đồng bộ qua git. Muốn chia sẻ dữ liệu mới thì export lại `Database/CreateDatabase.sql` (SSMS → Generate Scripts → Schema and data) rồi commit.
- **Không cần EF migration:** bảng/cột mới được khai báo trong `Backend.API/Data/DbSchemaUpdater.cs` và tự tạo khi API khởi động.
- File `Backend.API/appsettings.Local.json` (chuỗi kết nối riêng của từng máy) **không có trên GitHub** nên mỗi người phải tự tạo từ `appsettings.Local.example.json`.
- Luôn `git pull` trước khi bắt đầu làm và trước khi push để tránh code bị lệch giữa các máy.

## CÁC LỖI THƯỜNG GẶP KHI TEST

1. **Lỗi `0xe0434352` khi tạo máy ảo Android:** Tắt Visual Studio, nhấp chuột phải vào icon Visual Studio chọn **Run as Administrator**, sau đó vào Tools -> Android Device Manager để tạo lại máy ảo.
2. **App Mobile không gọi được API / Không đăng nhập được:** Đảm bảo `Backend.API` ĐÃ ĐƯỢC CHẠY (Ctrl+F5) TRƯỚC KHI mở App. App được cấu hình kết nối tự động tới `http://10.0.2.2:7000` (trỏ vào localhost của máy tính). Nếu chạy app trên **điện thoại thật** thì `10.0.2.2` không dùng được — phải dùng máy ảo Android.
3. **Lỗi `Filename too long` khi clone/pull:** xem *Bước 0* ở đầu file (clone vào thư mục ngắn hoặc bật `core.longpaths`).
4. **Lỗi Database khi chạy API:** Kiểm tra lại kĩ chuỗi kết nối trong `appsettings.json`, nếu vẫn lỗi hãy mở SSMS lên kiểm tra xem database `WebsiteTrangThietBiYTe` đã có đủ 80 sản phẩm trong bảng Products chưa. Xem log khi API khởi động: nếu có dòng "Không cập nhật được schema DB" thì tài khoản SQL đang dùng không có quyền tạo bảng.

*Chúc nhóm kiểm thử và bảo vệ Khóa Luận thành công!*
