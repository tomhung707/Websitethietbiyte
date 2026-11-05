# Kết quả kiểm thử chức năng qua API

Chạy lúc 05/11/2026 21:34 trên CSDL kiểm thử, API http://localhost:7020.

| Mã | Trường hợp | Kết quả mong đợi | Kết quả thực tế | Đánh giá |
|---|---|---|---|---|
| TC01 | Đăng nhập sai mật khẩu | Từ chối, mã 401 | Mã 401: Email hoặc mật khẩu không đúng | Đạt |
| TC02 | Đăng nhập đúng | Trả token, vai trò KhachHang | Mã 200, vai trò KhachHang | Đạt |
| TC03 | Gửi OTP cho email đã tồn tại | Báo email đã được sử dụng | Mã 400: Email đã được sử dụng | Đạt |
| TC04 | Đăng ký với OTP sai | Báo OTP không hợp lệ | Mã 400: Mã OTP không đúng hoặc đã hết hạn (sai quá 5 lần cần gửi lại mã mới) | Đạt |
| TC05 | Gọi API gợi ý khi chưa đăng nhập | Từ chối, mã 401 | Mã 401 | Đạt |
| TC06 | Gợi ý Top-K cho khách có lịch sử | Trả đúng 6 sản phẩm, không trùng | Mã 200, 6 sản phẩm, 6 sản phẩm khác nhau | Đạt |
| TC07 | Gợi ý ở trang chi tiết cho khách vãng lai | Trả 4 sản phẩm bán chạy, không chứa sản phẩm đang xem | Mã 200, 4 sản phẩm, không chứa sản phẩm 1 | Đạt |
| TC08 | Đặt hàng chưa xác nhận chính chủ | Từ chối đặt hàng | Mã 400: Bạn phải xác nhận đây là thông tin chính chủ trước khi đặt hàng | Đạt |
| TC09 | Đặt hàng sai địa giới | Báo lỗi địa chỉ | Mã 400: Xã/Phường không thuộc Tỉnh/Thành phố đã chọn | Đạt |
| TC10 | Đặt vượt số lượng tồn | Báo không đủ hàng, nêu số còn lại | Mã 400: Sản phẩm Máy đo huyết áp bắp tay Omron HEM-7120 không đủ số lượng tại chi nhánh đã chọn. (Còn lại: 48) | Đạt |
| TC11 | Đặt hàng hợp lệ | Tạo đơn Chờ xác nhận, tồn giảm 1, cộng phí 30.000 đ | Mã 201, đơn #1082 ChoXacNhan, tồn 48 → 47, tổng 3520000 (giá 3490000 + 30000) | Đạt |
| TC12 | Khách huỷ đơn chờ xác nhận | Đơn Đã huỷ, tồn kho được hoàn | Mã 200, trạng thái DaHuy, tồn 47 → 48 | Đạt |
| TC13 | Mở lại đơn đã huỷ | Từ chối | Mã 400: Đơn hàng đã hủy không thể chuyển sang trạng thái khác. Hãy tạo đơn mới. | Đạt |
| TC14 | Đánh giá sản phẩm chưa mua | Từ chối | Mã 400: Bạn chỉ có thể đánh giá sản phẩm sau khi đã mua và nhận hàng thành công. | Đạt |
| TC15 | Khách gọi API cập nhật tồn kho | Từ chối, mã 403 | Mã 403 | Đạt |
| TC16 | Cập nhật tồn kho số âm | Báo lỗi | Mã 400: Số lượng không được là số âm. | Đạt |
| TC17 | Xoá danh mục còn danh mục con | Từ chối, nêu lý do | Mã 400: Không thể xóa vì danh mục này đang chứa các danh mục con. | Đạt |
| TC18 | Khoá tài khoản quản trị viên | Từ chối | Mã 403: Không thể khóa tài khoản Admin. | Đạt |
| TC19 | Dashboard toàn thời gian | Trả KPI, chỉ số gợi ý | Mã 200, recommendedSales = 1, totalBehaviors = 413 | Đạt |
| TC20 | Gửi phiếu hỗ trợ thiếu nội dung | Báo lỗi nhập liệu | Mã 400: Vui lòng nhập chủ đề và mô tả vấn đề. | Đạt |
| TC21 | Gửi phiếu hỗ trợ hợp lệ | Tạo phiếu trạng thái Mới | Mã 200, phiếu #2, trạng thái Moi | Đạt |
| TC22 | Đặt hàng đồng thời khi kho còn 1 | Chỉ 1 đơn thành công, tồn kho bằng 0 | 10 vòng, mỗi vòng 10 yêu cầu gửi cùng lúc: số đơn thành công mỗi vòng [1, 1, 1, 1, 1, 1, 1, 1, 1, 1], tổng 10 đơn cho 10 sản phẩm; tồn cuối [0, 0, 0, 0, 0, 0, 0, 0, 0, 0] | Đạt |
| TC23 | Hỏi trợ lý khi chưa cấu hình khoá API | Từ chối, mã 503, đề nghị gọi hotline | Mã 503: Trợ lý AI chưa được bật. Bạn vui lòng gọi hotline 1900 1234 hoặc gửi phiếu hỗ trợ. | Đạt |
| TC28 | Gửi câu hỏi thứ 31 trong 10 phút từ cùng một máy | Từ chối, mã 429 | 30 câu đầu không bị chặn (0 lần 429), câu thứ 31: mã 429: Bạn đã hỏi khá nhiều trong thời gian ngắn, vui lòng thử lại sau ít phút. | Đạt |
| TC29 | Tải file Excel mẫu của chi nhánh | Trả file .xlsx | Mã 200, 13144 byte | Đạt |
| TC30 | Nhập file không phải .xlsx | Từ chối, nêu định dạng hỗ trợ | Mã 400: Chỉ hỗ trợ file .xlsx. Nếu đang dùng .xls hoặc .csv, hãy mở bằng Excel và lưu lại dạng .xlsx. | Đạt |
| TC31 | Kiểm tra file ở bước xem trước | Trả kết quả từng dòng, tồn kho không đổi | Mã 200, 1 dòng cập nhật, chưa lưu, tồn 100 → 100 | Đạt |
| TC32 | Xác nhận nhập file còn dòng lỗi | Không ghi dòng nào, báo lỗi theo dòng | Mã 200, 1 dòng lỗi, chưa lưu, tồn 100 → 100 | Đạt |
| TC33 | Xác nhận nhập file hợp lệ, chế độ cộng thêm | Tồn kho tăng đúng, ghi lịch sử nhập | Mã 200, đã lưu, tồn 100 → 107, số lần nhập 0 → 1 | Đạt |
| TC34 | Chi nhánh mới nhập kho lần đầu | Trước khi nhập khách chưa thấy; sau khi nhập chuyển Hoạt động | Trước khi nhập: khách không thấy; sau khi nhập: trạng thái HoatDong, khách thấy | Đạt |
| TC35 | Nhân viên kho nhập cho chi nhánh không được gán | Từ chối, mã 403 | Mã 403: Bạn chỉ được nhập kho cho chi nhánh của mình. | Đạt |
| TC36 | Đặt hàng có chọn ưu đãi | Máy chủ tự tính số tiền giảm, tổng tiền đúng | Mã 201, giá 4990000, giảm 12% = 598800, tổng 4421200 | Đạt |
| TC37 | Yêu cầu hoá đơn với mã số thuế sai | Từ chối, không tạo đơn | Mã 400: Mã số thuế không hợp lệ (doanh nghiệp 10 số, chi nhánh 13 số dạng 0101234567-001). | Đạt |
| TC38 | Lập hoá đơn khi đơn chuyển sang Đã giao | Cấp ký hiệu, số hoá đơn; tổng hoá đơn bằng tổng đơn | Mã 200, hoá đơn C26TME-61, tiền chưa thuế 4209873 + thuế 211327 = 4421200 | Đạt |
