# Dữ liệu demo cho Dashboard

Hai script trong thư mục này thêm dữ liệu mua bán để Dashboard, trang đánh giá, bảo hành và phiếu hỗ trợ có số liệu khi trình bày.

| Script | Việc làm |
|---|---|
| `sinh-du-lieu-demo.sql` | Thêm 45 khách (email `khach01` … `khach45@khachdemo.vn`, mật khẩu `123456`) cùng khoảng 600 đơn từ 01/05/2026 tới lúc chạy, đánh giá, yêu cầu bảo hành/đổi trả, 12 phiếu hỗ trợ và hành vi xem, thêm giỏ, mua |
| `xoa-du-lieu-demo.sql` | Xoá toàn bộ dữ liệu trên (mọi thứ gắn với email `@khachdemo.vn`), cộng trả tồn kho của đơn chưa xong |

## Chạy lại trước buổi trình bày

Script lấy **thời điểm chạy** làm mốc: đơn gần nhất rơi vào hôm chạy, đơn vài giờ trước còn chờ xác nhận. Chạy từ hôm trước thì Dashboard xem theo tuần sẽ trống. Vì vậy sáng hôm trình bày nên xoá rồi sinh lại (mất chưa tới một phút):

```
sqlcmd -S .\SQLEXPRESS -d WebsiteTrangThietBiYTe -I -f 65001 -i Database\du-lieu-demo\xoa-du-lieu-demo.sql
sqlcmd -S .\SQLEXPRESS -d WebsiteTrangThietBiYTe -I -f 65001 -i Database\du-lieu-demo\sinh-du-lieu-demo.sql
```

## Lưu ý

- Dữ liệu demo **không** dùng cho thực nghiệm Chương 5. Trước khi chạy lại `ThucNghiemGoiY`, chạy `xoa-du-lieu-demo.sql` để cơ sở dữ liệu trở về dữ liệu gốc.
- Số liệu sinh ngẫu nhiên nên mỗi lần chạy hơi khác nhau, nhưng xu hướng luôn giống nhau: doanh thu theo tháng tăng dần, có đơn chờ xác nhận, bảo hành chờ duyệt, phiếu hỗ trợ đang mở và khách mới trong tuần.
