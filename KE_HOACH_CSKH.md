# Kế hoạch: Chăm sóc khách hàng (Nhóm A)

Mục tiêu: thêm 4 tính năng chăm sóc khách hàng mà **không làm vỡ phần đang chạy**.
Mỗi bước dưới đây **tự hoàn chỉnh**: làm xong → build → test → commit. Dừng ở bất kỳ bước nào thì dự án vẫn chạy bình thường.

Đánh dấu `[x]` khi xong một bước để người làm tiếp biết đang ở đâu.

## Quy ước chung (áp dụng cho mọi bước)

- **Database:** không chạy EF migration. Bảng/cột mới thêm vào `Backend.API/Data/DbSchemaUpdater.cs` (câu lệnh `IF ... IS NULL` để chạy lại nhiều lần không lỗi). Sau khi xong cả kế hoạch thì export lại `Database/CreateDatabase.sql`.
- **Phân quyền:** API CSKH dùng `[Authorize(Roles = "Admin,NhanVienCSKH")]`; API phía khách dùng `[Authorize]` và chỉ trả dữ liệu của chính người đó.
- **Giao diện admin:** dùng lại các class `dash-card`, `dash-chip c-*`, `dash-pill`, `dash-table` trong `WebAdmin/wwwroot/css/site.css`; chữ hiển thị trạng thái đi qua helper `HienThi` (`WebAdmin/Helpers/HienThi.cs`, `WebClient/Helpers/HienThi.cs`).
- **Không sửa** luồng đặt hàng, bảo hành, đánh giá đang có — chỉ đọc dữ liệu của chúng.
- Kiểm tra mỗi bước: `dotnet build` 3 project + `dotnet test Backend.API.Tests`, mở trang mới trên trình duyệt.

---

## Bước 0 — Chốt phần đang làm  `[x]`
- Commit + push phần Dashboard mới và giao diện Đơn hàng (đang nằm trong working tree).
- **Không đổi DB.**

## Bước 1 — Hồ sơ khách hàng 360° (chỉ đọc)  `[x]`
Nâng cấp trang `WebAdmin/Users/Details` có sẵn, **không thêm bảng**.
- API `GET api/users/{id}/details` trả thêm: tổng chi tiêu (đơn đã giao), số đơn theo trạng thái, giá trị TB/đơn, ngày mua đầu/gần nhất, số ngày từ lần mua gần nhất, top 5 sản phẩm hay mua, danh sách yêu cầu bảo hành, danh sách đánh giá đã viết (số sao, nội dung, đã phản hồi chưa).
- View: hàng ô chỉ số trên cùng + các tab "Đơn hàng / Bảo hành / Đánh giá / Sản phẩm hay mua".
- Xong khi: mở hồ sơ 1 khách thấy đủ số liệu, khớp với trang Đơn hàng.

## Bước 2 — Ghi chú nội bộ cho khách  `[x]`
- **Bảng mới** `CustomerNotes` (NoteId, UserId, NhanVienId, NoiDung, NgayTao) — thêm vào `DbSchemaUpdater` + model + `AppDbContext`.
- API: `GET/POST/DELETE api/customers/{userId}/notes` (CSKH/Admin).
- View: khung "Ghi chú nội bộ" trong hồ sơ 360° (thêm/xoá, hiện tên nhân viên + thời gian). Khách **không** thấy.
- Xong khi: thêm ghi chú, tải lại trang vẫn còn; khách đăng nhập web không thấy.

## Bước 3 — Phân nhóm khách hàng tự động  `[x]`
Tính toán từ dữ liệu có sẵn, **không thêm bảng**.
- Lớp `Backend.API/Models/CustomerSegment.cs` chứa quy tắc (dễ chỉnh ngưỡng):
  - **VIP:** tổng chi tiêu ≥ 20 triệu hoặc ≥ 5 đơn đã giao
  - **Thân thiết:** ≥ 2 đơn đã giao
  - **Mới:** đăng ký ≤ 30 ngày hoặc chưa có đơn đã giao
  - **Sắp rời bỏ:** từng mua nhưng > 90 ngày chưa đặt đơn
  - **Cần chú ý:** tỷ lệ hủy ≥ 30% hoặc có đánh giá ≤ 2 sao / bảo hành bị từ chối
- API `GET api/customers?nhom=VIP&tuKhoa=...` trả danh sách khách kèm nhóm + tổng chi tiêu + lần mua gần nhất.
- View: trang "Khách hàng" mới trong menu admin (thẻ đếm theo nhóm + bảng lọc), nhãn nhóm hiện trong hồ sơ 360°.
- Xong khi: tổng số khách ở các nhóm hợp lý, bấm thẻ nhóm lọc đúng.

## Bước 4 — Phiếu hỗ trợ (ticket): backend  `[x]`
- **Bảng mới** `SupportTickets` (TicketId, UserId, OrderId?, ChuDe, LoaiVanDe, MucDoUuTien, TrangThai, NhanVienPhuTrachId?, NgayTao, NgayCapNhat) và `SupportMessages` (MessageId, TicketId, NguoiGuiId, LaNhanVien, NoiDung, NgayTao).
- Trạng thái: `Moi → DangXuLy → ChoKhachPhanHoi → DaGiaiQuyet → DaDong`.
- API khách: tạo ticket, xem ticket của mình, gửi tin nhắn. API CSKH: danh sách + lọc, nhận xử lý, trả lời, đổi trạng thái.
- Test API bằng Swagger. **Chưa có giao diện** ở bước này nên không ảnh hưởng web.

## Bước 5 — Ticket: giao diện khách (WebClient)  `[x]`
- Trang "Hỗ trợ của tôi": danh sách ticket + nút "Gửi yêu cầu hỗ trợ" (chọn đơn hàng liên quan nếu có).
- Trang chi tiết ticket dạng hội thoại.
- Link trong menu tài khoản và trang chi tiết đơn ("Cần hỗ trợ về đơn này?").

## Bước 6 — Ticket: giao diện CSKH (WebAdmin) + email  `[x]`
- Trang "Hỗ trợ khách hàng": lọc theo trạng thái / ưu tiên / "của tôi", nhận xử lý, trả lời, đổi trạng thái.
- Gửi email cho khách khi nhân viên trả lời hoặc đóng ticket (dùng lại `EmailService`).
- Thêm "Ticket mới" vào ô **Cần xử lý** trên Dashboard; ticket hiện trong hồ sơ 360°.

## Bước 7 — Nhắc việc chăm sóc sau mua  `[x]`
- Trang "Cần chăm sóc" trong admin, các tab tính tự động:
  - Đơn giao 3–30 ngày chưa đánh giá → nhắc khách đánh giá
  - Bảo hành sắp hết hạn trong 30 ngày (dùng `WarrantyPolicy` có sẵn)
  - Vật tư tiêu hao mua lần cuối 30–180 ngày → gợi ý mua lại
  - Khách nhóm "Sắp rời bỏ" (từ bước 3)
- **Bảng mới** `CareActivities` (UserId, LoaiViec, ThamChieuId, KetQua, NhanVienId, NgayThucHien) để đánh dấu "đã liên hệ" → không hiện lại.
- Nút gửi email nhắc nhanh theo mẫu.

## Bước 8 — Hoàn tất  `[ ]`
- Export lại `Database/CreateDatabase.sql`, cập nhật `HUONG_DAN_CHAY.md` (tài khoản demo CSKH, đường dẫn trang mới).
- Commit + push.

---

### Ước lượng
| Bước | Độ lớn | Đổi DB |
|---|---|---|
| 0 | rất nhỏ | không |
| 1 | vừa | không |
| 2 | nhỏ | 1 bảng |
| 3 | vừa | không |
| 4 | vừa | 2 bảng |
| 5 | vừa | không |
| 6 | vừa | không |
| 7 | lớn | 1 bảng |
| 8 | nhỏ | export |

Mỗi phiên làm việc nên nhắm **1–2 bước**, commit sau mỗi bước.
