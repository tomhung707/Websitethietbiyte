-- =====================================================================
-- Sinh thêm dữ liệu mua bán, đánh giá, bảo hành để demo Dashboard (KHÔNG dùng cho thực nghiệm Chương 5)
-- Khoảng thời gian: từ 01/05/2026 tới thời điểm chạy script.
-- Mọi dữ liệu sinh ra gắn với khách hàng có email đuôi @khachdemo.vn, nên xoá sạch được bằng xoa-du-lieu-demo.sql.
-- Mật khẩu của khách demo giống khachhang1@gmail.com (123456).
-- Cách chạy:  sqlcmd -S .\SQLEXPRESS -d WebsiteTrangThietBiYTe -I -f 65001 -i Database\du-lieu-demo\sinh-du-lieu-demo.sql
-- Nên sao lưu cơ sở dữ liệu trước khi chạy.
-- =====================================================================
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM Users WHERE Email LIKE N'%@khachdemo.vn')
BEGIN
    RAISERROR(N'Đã có dữ liệu demo. Chạy xoa-du-lieu-demo.sql trước nếu muốn sinh lại.', 16, 1);
    RETURN;
END

BEGIN TRAN;

DECLARE @bayGio datetime = GETDATE();
DECLARE @batDau date = '2026-05-01';
DECLARE @roleKH int = (SELECT RoleId FROM Roles WHERE RoleName = N'KhachHang');
DECLARE @matKhau nvarchar(200) = (SELECT PasswordHash FROM Users WHERE Email = N'khachhang1@gmail.com');
DECLARE @nvXuLy int = (SELECT TOP 1 u.UserId FROM Users u JOIN Roles r ON r.RoleId = u.RoleId WHERE r.RoleName = N'NhanVienCSKH' ORDER BY u.UserId);
DECLARE @chiNhanh int = (SELECT MIN(ChiNhanhId) FROM ChiNhanh WHERE TrangThai = N'HoatDong');
DECLARE @kyHieu nvarchar(20) = N'C26TME';

-- ---------- 1. Khách hàng demo ----------
DECLARE @ho TABLE (i int IDENTITY(0,1), s nvarchar(20));
INSERT @ho (s) VALUES (N'Nguyễn'),(N'Trần'),(N'Lê'),(N'Phạm'),(N'Hoàng'),(N'Huỳnh'),(N'Phan'),(N'Vũ'),(N'Võ'),(N'Đặng'),(N'Bùi'),(N'Đỗ'),(N'Hồ'),(N'Ngô'),(N'Dương');
DECLARE @dem TABLE (i int IDENTITY(0,1), s nvarchar(20));
INSERT @dem (s) VALUES (N'Văn'),(N'Thị'),(N'Minh'),(N'Ngọc'),(N'Thanh'),(N'Quốc'),(N'Hoài'),(N'Gia'),(N'Thu'),(N'Đức'),(N'Bảo'),(N'Khánh');
DECLARE @ten TABLE (i int IDENTITY(0,1), s nvarchar(20));
INSERT @ten (s) VALUES (N'An'),(N'Bình'),(N'Châu'),(N'Dũng'),(N'Hà'),(N'Hải'),(N'Hạnh'),(N'Hiếu'),(N'Hoa'),(N'Hùng'),(N'Hương'),(N'Khoa'),(N'Lan'),(N'Linh'),(N'Long'),
                     (N'Mai'),(N'Nam'),(N'Ngân'),(N'Nhi'),(N'Phúc'),(N'Quân'),(N'Quỳnh'),(N'Sơn'),(N'Tâm'),(N'Thảo'),(N'Trang'),(N'Trí'),(N'Tú'),(N'Vy'),(N'Yến');
DECLARE @dauSo TABLE (i int IDENTITY(0,1), s varchar(3));
INSERT @dauSo (s) VALUES ('090'),('091'),('093'),('094'),('096'),('097'),('098'),('032'),('035'),('038'),('070'),('077'),('086');
DECLARE @duong TABLE (i int IDENTITY(0,1), s nvarchar(50));
INSERT @duong (s) VALUES (N'Nguyễn Văn Linh'),(N'Lê Lợi'),(N'Trần Hưng Đạo'),(N'Hai Bà Trưng'),(N'Lý Thường Kiệt'),(N'Cách Mạng Tháng Tám'),
                         (N'Nguyễn Trãi'),(N'Phan Đăng Lưu'),(N'Võ Văn Tần'),(N'Điện Biên Phủ'),(N'Pasteur'),(N'Lê Văn Sỹ');

CREATE TABLE #kh (UserId int PRIMARY KEY, NgayTao datetime, w float);

DECLARE @i int = 1, @n int = 45;
WHILE @i <= @n
BEGIN
    -- NEWID() trong WHERE bị tính lại cho từng dòng, nên bốc chỉ số ngẫu nhiên vào biến trước
    DECLARE @a int = ABS(CHECKSUM(NEWID())) % 15, @b int = ABS(CHECKSUM(NEWID())) % 12, @c int = ABS(CHECKSUM(NEWID())) % 30,
            @e int = ABS(CHECKSUM(NEWID())) % 13, @f int = ABS(CHECKSUM(NEWID())) % 12;
    DECLARE @hoTen nvarchar(100) =
        (SELECT s FROM @ho WHERE i = @a) + N' ' + (SELECT s FROM @dem WHERE i = @b) + N' ' + (SELECT s FROM @ten WHERE i = @c);
    DECLARE @sdt varchar(10) = (SELECT s FROM @dauSo WHERE i = @e)
                               + RIGHT('0000000' + CAST(ABS(CHECKSUM(NEWID())) % 10000000 AS varchar(7)), 7);
    DECLARE @tinh int, @px int;
    SELECT TOP 1 @tinh = TinhId, @px = PhuongXaId FROM PhuongXa ORDER BY NEWID();
    DECLARE @soNha nvarchar(200) = CAST(1 + ABS(CHECKSUM(NEWID())) % 250 AS nvarchar(5)) + N' ' + (SELECT s FROM @duong WHERE i = @f);
    -- 35 khách cũ tạo trong tháng 3-5, 5 khách tạo trong 45 ngày gần đây, 5 khách mới đăng ký trong tuần này
    DECLARE @ngayTao datetime = CASE WHEN @i <= 35 THEN DATEADD(minute, ABS(CHECKSUM(NEWID())) % (50 * 1440), '2026-03-20')
        WHEN @i <= 40 THEN DATEADD(minute, -(7 * 1440 + ABS(CHECKSUM(NEWID())) % (38 * 1440)), @bayGio)
        ELSE DATEADD(minute, -(60 + ABS(CHECKSUM(NEWID())) % (6 * 1440)), @bayGio) END;

    INSERT Users (HoTen, Email, SDT, PasswordHash, DiaChi, TrangThai, NgayTao, RoleId, SoNhaTenDuong, TinhId, PhuongXaId)
    VALUES (@hoTen, N'khach' + RIGHT('00' + CAST(@i AS nvarchar(3)), 2) + N'@khachdemo.vn', @sdt, @matKhau,
            @soNha + N', ' + (SELECT TenPhuongXa FROM PhuongXa WHERE PhuongXaId = @px) + N', ' + (SELECT TenTinh FROM Tinh WHERE TinhId = @tinh),
            1, @ngayTao, @roleKH, @soNha, @tinh, @px);
    -- Khoảng 1/5 là khách quen, mua thường xuyên hơn
    INSERT #kh VALUES (SCOPE_IDENTITY(), @ngayTao, CASE WHEN @i % 5 = 0 THEN 6.0 ELSE 1.0 END);
    SET @i += 1;
END

-- ---------- 2. Sản phẩm và trọng số bán chạy ----------
CREATE TABLE #sp (ProductId int PRIMARY KEY, Gia decimal(18,2), BaoHanhThang int, w float);
INSERT #sp
SELECT p.ProductId, p.Gia, p.BaoHanhThang,
       CASE WHEN p.Gia < 300000 THEN 0.7 WHEN p.Gia < 1000000 THEN 1.2 WHEN p.Gia <= 6000000 THEN 2.0 ELSE 0.5 END
FROM Products p
WHERE p.TrangThai = 1 AND EXISTS (SELECT 1 FROM Inventory i WHERE i.ProductId = p.ProductId AND i.ChiNhanhId = @chiNhanh);
-- 15 sản phẩm bán chạy
UPDATE s SET w = w * 5 FROM #sp s WHERE ProductId IN (SELECT TOP 15 ProductId FROM #sp WHERE Gia BETWEEN 500000 AND 6000000 ORDER BY NEWID());

-- ---------- 3. Đơn hàng ----------
CREATE TABLE #don (OrderId int PRIMARY KEY, UserId int, NgayDat datetime, TrangThai nvarchar(20), NgayGiao datetime NULL);

DECLARE @ngay date = @batDau, @soNgay int = DATEDIFF(day, @batDau, @bayGio), @d int = 0;
WHILE @ngay <= CAST(@bayGio AS date)
BEGIN
    -- Số đơn trung bình mỗi ngày tăng dần từ 1 lên 7, cuối tuần đông hơn.
    -- 10/08 - 30/09 đã có sẵn nhiều đơn giá trị lớn trong dữ liệu mẫu gốc nên chỉ sinh thêm 1/5, để doanh thu theo tháng vẫn tăng đều.
    DECLARE @tb float = (1.0 + 6.0 * @d / NULLIF(@soNgay, 0))
                        * CASE WHEN @ngay BETWEEN '2026-08-10' AND '2026-09-30' THEN 0.2 ELSE 1.0 END;
    DECLARE @soDon int = CAST(FLOOR(RAND(CHECKSUM(NEWID())) * (2 * @tb + 1)) AS int)
                         + CASE WHEN DATEPART(weekday, @ngay) IN (1, 7) AND RAND(CHECKSUM(NEWID())) < 0.6 THEN 1 ELSE 0 END;
    DECLARE @k int = 0;
    WHILE @k < @soDon
    BEGIN
        DECLARE @r float = RAND(CHECKSUM(NEWID()));
        DECLARE @gio int = CASE WHEN @r < 0.35 THEN 19 + ABS(CHECKSUM(NEWID())) % 4
                                WHEN @r < 0.60 THEN 11 + ABS(CHECKSUM(NEWID())) % 3
                                ELSE 7 + ABS(CHECKSUM(NEWID())) % 16 END;
        DECLARE @ngayDat datetime = DATEADD(second, ABS(CHECKSUM(NEWID())) % 3600, DATEADD(hour, @gio, CAST(@ngay AS datetime)));
        IF @ngayDat < @bayGio
        BEGIN
            DECLARE @uid int = (SELECT TOP 1 UserId FROM #kh WHERE NgayTao < @ngayDat
                                ORDER BY -LOG(RAND(CHECKSUM(NEWID())) + 1e-9) / w);
            IF @uid IS NOT NULL
            BEGIN
                DECLARE @tuoi float = DATEDIFF(minute, @ngayDat, @bayGio) / 1440.0;
                SET @r = RAND(CHECKSUM(NEWID()));
                DECLARE @tt nvarchar(20) =
                    -- Giao nội thành trong khoảng 1-2 ngày: đơn càng mới càng nhiều khả năng còn đang xử lý
                    CASE WHEN @tuoi < 0.25 THEN CASE WHEN @r < 0.85 THEN N'ChoXacNhan' ELSE N'DaXacNhan' END
                         WHEN @tuoi < 1    THEN CASE WHEN @r < 0.10 THEN N'ChoXacNhan' WHEN @r < 0.45 THEN N'DaXacNhan' ELSE N'DangGiao' END
                         WHEN @tuoi < 2    THEN CASE WHEN @r < 0.30 THEN N'DangGiao' WHEN @r < 0.97 THEN N'DaGiao' ELSE N'DaHuy' END
                         ELSE CASE WHEN @r < 0.91 THEN N'DaGiao' ELSE N'DaHuy' END END;
                DECLARE @thanhToan nvarchar(20) = CASE WHEN RAND(CHECKSUM(NEWID())) < 0.65 THEN N'COD' ELSE N'Transfer' END;
                DECLARE @giaoHang nvarchar(30) = CASE WHEN RAND(CHECKSUM(NEWID())) < 0.80 THEN N'GiaoHangTieuChuan' ELSE N'GiaoHangHoaToc' END;
                -- Giao hoả tốc: giao xong trong ngày (3-8 giờ sau khi đặt)
                IF @giaoHang = N'GiaoHangHoaToc' AND @tuoi >= 0.35 AND @tt <> N'DaHuy' SET @tt = N'DaGiao';
                DECLARE @ngayGiao datetime = CASE WHEN @tt <> N'DaGiao' THEN NULL
                    WHEN @giaoHang = N'GiaoHangHoaToc' THEN DATEADD(minute, 180 + ABS(CHECKSUM(NEWID())) % 300, @ngayDat)
                    ELSE DATEADD(minute, 1080 + ABS(CHECKSUM(NEWID())) % 1560, @ngayDat) END;
                IF @ngayGiao > @bayGio SET @ngayGiao = DATEADD(minute, -30, @bayGio);

                INSERT Orders (UserId, NgayDat, TrangThai, TongTien, DiaChiGiao, SDTNhan, GhiChu, NhanVienXuLyId, PhuongThucThanhToan, DaThanhToan,
                               PhuongThucGiaoHang, SoNhaTenDuongGiao, TinhId, PhuongXaId, XacNhanChinhChu, NgayGiaoThanhCong, ChiNhanhId, SoTienGiam, XuatHoaDon)
                SELECT u.UserId, @ngayDat, @tt, 0, u.DiaChi, u.SDT, NULL,
                       CASE WHEN @tt = N'ChoXacNhan' THEN NULL ELSE @nvXuLy END,
                       @thanhToan, CASE WHEN @thanhToan = N'Transfer' AND @tt <> N'DaHuy' OR @tt = N'DaGiao' THEN 1 ELSE 0 END,
                       @giaoHang, u.SoNhaTenDuong, u.TinhId, u.PhuongXaId, 1, @ngayGiao, @chiNhanh, 0, 0
                FROM Users u WHERE u.UserId = @uid;
                DECLARE @oid int = SCOPE_IDENTITY();
                INSERT #don VALUES (@oid, @uid, @ngayDat, @tt, @ngayGiao);

                -- 1 đến 3 sản phẩm, mỗi sản phẩm 1 hoặc 2 cái
                SET @r = RAND(CHECKSUM(NEWID()));
                DECLARE @soMon int = CASE WHEN @r < 0.62 THEN 1 WHEN @r < 0.88 THEN 2 ELSE 3 END, @m int = 0;
                DECLARE @dangCho bit = CASE WHEN @tt IN (N'ChoXacNhan', N'DaXacNhan', N'DangGiao') THEN 1 ELSE 0 END;
                WHILE @m < @soMon
                BEGIN
                    DECLARE @sl int = CASE WHEN RAND(CHECKSUM(NEWID())) < 0.85 THEN 1 ELSE 2 END;
                    -- Đơn chưa xong còn giữ hàng trong kho nên chỉ chọn sản phẩm còn đủ tồn
                    DECLARE @pid int = (SELECT TOP 1 s.ProductId FROM #sp s
                        WHERE NOT EXISTS (SELECT 1 FROM OrderDetails od WHERE od.OrderId = @oid AND od.ProductId = s.ProductId)
                          AND (@dangCho = 0 OR EXISTS (SELECT 1 FROM Inventory iv WHERE iv.ProductId = s.ProductId AND iv.ChiNhanhId = @chiNhanh AND iv.SoLuongTon >= @sl + 3))
                        ORDER BY -LOG(RAND(CHECKSUM(NEWID())) + 1e-9) / s.w);
                    IF @pid IS NOT NULL
                    BEGIN
                        INSERT OrderDetails (OrderId, ProductId, SoLuong, DonGia) SELECT @oid, @pid, @sl, Gia FROM #sp WHERE ProductId = @pid;
                        IF @dangCho = 1
                            UPDATE Inventory SET SoLuongTon -= @sl, NgayCapNhat = @ngayDat WHERE ProductId = @pid AND ChiNhanhId = @chiNhanh;
                        -- Hành vi trước khi mua: xem 1-3 lần, thêm vào giỏ, rồi mua (ghi lúc đặt đơn như API)
                        INSERT UserBehaviors (UserId, ProductId, LoaiHanhVi, ThoiGian, GiaTri)
                        SELECT @uid, @pid, N'Xem', DATEADD(minute, -(30 + ABS(CHECKSUM(NEWID())) % 4000), @ngayDat), 1.0
                        FROM (VALUES (1),(2),(3)) v(x) WHERE v.x <= 1 + ABS(CHECKSUM(NEWID())) % 3;
                        INSERT UserBehaviors (UserId, ProductId, LoaiHanhVi, ThoiGian, GiaTri)
                        VALUES (@uid, @pid, N'ThemGioHang', DATEADD(minute, -(5 + ABS(CHECKSUM(NEWID())) % 25), @ngayDat), 2.0),
                               (@uid, @pid, N'Mua', @ngayDat, 3.0);
                    END
                    SET @m += 1;
                END

                UPDATE o SET TongTien = ISNULL((SELECT SUM(SoLuong * DonGia) FROM OrderDetails WHERE OrderId = o.OrderId), 0)
                                        + CASE WHEN o.PhuongThucGiaoHang = N'GiaoHangHoaToc' THEN 50000 ELSE 30000 END
                FROM Orders o WHERE o.OrderId = @oid;
            END
        END
        SET @k += 1;
    END
    SET @ngay = DATEADD(day, 1, @ngay);
    SET @d += 1;
END

-- Hoá đơn GTGT: đơn đã giao được lập hoá đơn theo thứ tự ngày giao, nối tiếp số hiện có
DECLARE @soHDCuoi int = ISNULL((SELECT MAX(SoHoaDon) FROM Orders WHERE KyHieuHoaDon = @kyHieu), 0);
;WITH hd AS (SELECT d.OrderId, d.NgayGiao, ROW_NUMBER() OVER (ORDER BY d.NgayGiao, d.OrderId) rn FROM #don d WHERE d.TrangThai = N'DaGiao')
UPDATE o SET KyHieuHoaDon = @kyHieu, SoHoaDon = @soHDCuoi + hd.rn, NgayLapHoaDon = hd.NgayGiao
FROM Orders o JOIN hd ON hd.OrderId = o.OrderId;

-- Lượt xem, tìm kiếm không dẫn tới mua (để gợi ý và thống kê có thêm tín hiệu)
INSERT UserBehaviors (UserId, ProductId, LoaiHanhVi, ThoiGian, GiaTri)
SELECT k.UserId, s.ProductId, CASE WHEN x.r < 0.75 THEN N'Xem' ELSE N'TimKiem' END,
       DATEADD(minute, ABS(CHECKSUM(NEWID())) % NULLIF(DATEDIFF(minute, k.NgayTao, @bayGio), 0), k.NgayTao), 1.0
FROM #kh k
CROSS APPLY (SELECT TOP (4 + ABS(CHECKSUM(NEWID(), k.UserId)) % 12) ProductId FROM #sp ORDER BY NEWID()) s
CROSS APPLY (SELECT RAND(CHECKSUM(NEWID())) r) x;

-- ---------- 4. Đánh giá ----------
DECLARE @nd TABLE (sao int, i int, s nvarchar(300));
INSERT @nd VALUES
 (5,0,N'Máy dùng rất ổn, đo nhanh và chính xác, giao hàng đúng hẹn.'),
 (5,1,N'Hàng chính hãng, đóng gói cẩn thận, sẽ tiếp tục ủng hộ cửa hàng.'),
 (5,2,N'Mua cho bố mẹ dùng, màn hình to dễ đọc, cả nhà rất hài lòng.'),
 (5,3,N'Nhân viên tư vấn nhiệt tình, sản phẩm đúng như mô tả.'),
 (5,4,N'Giao trong hai ngày, sản phẩm chất lượng, giá hợp lý.'),
 (4,0,N'Sản phẩm tốt, chỉ có hộp hơi móp nhẹ khi giao.'),
 (4,1,N'Dùng ổn, pin khá bền, giá hơi cao một chút.'),
 (4,2,N'Chất lượng ổn so với giá, hướng dẫn sử dụng dễ hiểu.'),
 (4,3,N'Đo khá chuẩn, so với máy ở phòng khám lệch không đáng kể.'),
 (3,0,N'Dùng tạm được, kết quả đôi khi chênh giữa hai lần đo.'),
 (3,1,N'Sản phẩm bình thường, giao hàng hơi chậm.'),
 (3,2,N'Chất liệu ổn nhưng phụ kiện đi kèm hơi ít.'),
 (2,0,N'Máy hay báo lỗi khi đo, phải đo lại nhiều lần.'),
 (2,1,N'Giao trễ so với hẹn, sản phẩm chưa như kỳ vọng.'),
 (1,0,N'Sản phẩm không hoạt động sau vài ngày, đã gửi yêu cầu bảo hành.');

CREATE TABLE #dg (UserId int, ProductId int, NgayGiao datetime, sao int);
INSERT #dg
SELECT x.UserId, x.ProductId, x.NgayGiao,
       CASE WHEN x.r < 0.55 THEN 5 WHEN x.r < 0.84 THEN 4 WHEN x.r < 0.94 THEN 3 WHEN x.r < 0.985 THEN 2 ELSE 1 END
FROM (
    SELECT d.UserId, od.ProductId, MIN(d.NgayGiao) NgayGiao, RAND(CHECKSUM(NEWID())) r, RAND(CHECKSUM(NEWID())) chon
    FROM #don d JOIN OrderDetails od ON od.OrderId = d.OrderId
    WHERE d.TrangThai = N'DaGiao'
    GROUP BY d.UserId, od.ProductId
) x WHERE x.chon < 0.45;

INSERT Reviews (ProductId, UserId, SoSao, NoiDung, NgayDanhGia, DaDuyet, PhanHoi, NgayPhanHoi)
SELECT g.ProductId, g.UserId, g.sao, n.s, t.ngay,
       CASE WHEN t.ngay > DATEADD(day, -4, @bayGio) AND p.r < 0.6 THEN 0 ELSE 1 END,
       -- Đánh giá cũ hơn 4 ngày đã được phản hồi gần hết (đánh giá thấp luôn được phản hồi); đánh giá mới còn chờ nhân viên
       CASE WHEN t.ngay <= DATEADD(day, -4, @bayGio) AND (g.sao <= 3 OR p.r < 0.9)
            THEN CASE WHEN g.sao <= 3 THEN N'MedEquip xin lỗi vì trải nghiệm chưa tốt. Bộ phận chăm sóc khách hàng sẽ liên hệ để hỗ trợ anh/chị sớm nhất.'
                      ELSE N'MedEquip cảm ơn anh/chị đã tin tưởng và ủng hộ cửa hàng!' END END,
       CASE WHEN t.ngay <= DATEADD(day, -4, @bayGio) AND (g.sao <= 3 OR p.r < 0.9) THEN DATEADD(hour, 3 + ABS(CHECKSUM(NEWID())) % 40, t.ngay) END
FROM #dg g
CROSS APPLY (SELECT CASE WHEN v.ngay > @bayGio THEN DATEADD(minute, -10, @bayGio) ELSE v.ngay END ngay
             FROM (SELECT DATEADD(minute, 600 + ABS(CHECKSUM(NEWID())) % (9 * 1440), g.NgayGiao) ngay) v) t
CROSS APPLY (SELECT RAND(CHECKSUM(NEWID())) r) p
CROSS APPLY (SELECT TOP 1 s FROM @nd WHERE sao = g.sao ORDER BY NEWID()) n;

INSERT UserBehaviors (UserId, ProductId, LoaiHanhVi, ThoiGian, GiaTri)
SELECT r.UserId, r.ProductId, N'DanhGia', r.NgayDanhGia, 2.0
FROM Reviews r JOIN #kh k ON k.UserId = r.UserId;

-- ---------- 5. Yêu cầu bảo hành, đổi trả ----------
DECLARE @mt TABLE (vd nvarchar(50), i int, s nvarchar(300));
INSERT @mt VALUES
 (N'Lỗi kỹ thuật',0,N'Máy không lên nguồn dù đã thay pin mới.'),
 (N'Lỗi kỹ thuật',1,N'Màn hình báo lỗi khi đo, tắt mở lại vẫn không hết.'),
 (N'Lỗi kỹ thuật',2,N'Kết quả đo chênh lệch lớn giữa các lần đo liên tiếp.'),
 (N'Bể vỡ',0,N'Hộp bị móp, vỏ máy nứt một góc ngay khi nhận hàng.'),
 (N'Giao sai',0,N'Giao sai mẫu so với đơn đặt, thiếu dây sạc đi kèm.'),
 (N'Khác',0,N'Muốn đổi sang mẫu có kết nối Bluetooth để theo dõi trên điện thoại.');

INSERT WarrantyRequests (UserId, OrderDetailId, LoaiYeuCau, VanDeGapPhai, MoTaChiTiet, TrangThai, LyDoTuChoi, NgayTao, NgayCapNhat)
SELECT y.UserId, y.OrderDetailId, y.loai, y.vd, m.s, t.tt,
       CASE WHEN t.tt = N'TuChoi' THEN N'Sản phẩm hư hỏng do rơi vỡ trong quá trình sử dụng, không thuộc phạm vi bảo hành.' END,
       y.ngay,
       CASE WHEN t.tt <> N'ChoDuyet' THEN DATEADD(hour, 6 + ABS(CHECKSUM(NEWID())) % 60, y.ngay) END
FROM (
    SELECT d.UserId, od.OrderDetailId, c.loai, c.vd,
           CASE WHEN c.loai = N'DoiTra' THEN DATEADD(minute, 1440 + ABS(CHECKSUM(NEWID())) % (12 * 1440), d.NgayGiao)
                -- Bảo hành: gửi sau 20 ngày, vẫn trong thời hạn bảo hành của sản phẩm
                ELSE DATEADD(day, 20 + ABS(CHECKSUM(NEWID())) % (CASE WHEN s.BaoHanhThang * 30 - 25 < 100 THEN s.BaoHanhThang * 30 - 25 ELSE 100 END), d.NgayGiao) END ngay
    FROM #don d
    JOIN OrderDetails od ON od.OrderId = d.OrderId
    JOIN #sp s ON s.ProductId = od.ProductId
    CROSS APPLY (SELECT RAND(CHECKSUM(NEWID())) r, RAND(CHECKSUM(NEWID())) r2) x
    CROSS APPLY (SELECT CASE WHEN x.r2 < 0.55 AND s.BaoHanhThang > 0 THEN N'BaoHanh' ELSE N'DoiTra' END loai) l
    CROSS APPLY (SELECT l.loai,
                        CASE WHEN l.loai = N'BaoHanh' THEN N'Lỗi kỹ thuật'
                             ELSE CASE WHEN x.r2 < 0.75 THEN N'Lỗi kỹ thuật' WHEN x.r2 < 0.85 THEN N'Bể vỡ' WHEN x.r2 < 0.95 THEN N'Giao sai' ELSE N'Khác' END END vd) c
    WHERE d.TrangThai = N'DaGiao' AND x.r < 0.07
) y
CROSS APPLY (SELECT TOP 1 s FROM @mt WHERE vd = y.vd ORDER BY NEWID()) m
CROSS APPLY (SELECT CASE WHEN DATEDIFF(hour, y.ngay, @bayGio) < 96 THEN N'ChoDuyet'
                         WHEN DATEDIFF(day, y.ngay, @bayGio) < 10 THEN CASE WHEN RAND(CHECKSUM(NEWID())) < 0.5 THEN N'DaDuyet' ELSE N'DangXuLy' END
                         WHEN RAND(CHECKSUM(NEWID())) < 0.85 THEN N'HoanThanh' ELSE N'TuChoi' END tt) t
WHERE y.ngay < @bayGio;

-- ---------- 6. Phiếu hỗ trợ ----------
-- Mỗi phiếu: số ngày trước, chủ đề, loại, mức ưu tiên, lời khách, lời nhân viên
DECLARE @phieu TABLE (i int IDENTITY(1,1), truoc float, chuDe nvarchar(200), loai nvarchar(20), uuTien nvarchar(20), khach nvarchar(500), nv nvarchar(500));
INSERT @phieu (truoc, chuDe, loai, uuTien, khach, nv) VALUES
 (0.2,  N'Chưa nhận được mã xác nhận chuyển khoản', N'ThanhToan', N'Cao', N'Tôi đã chuyển khoản cho đơn hàng nhưng đơn vẫn hiện chưa thanh toán, nhờ cửa hàng kiểm tra giúp.', NULL),
 (0.7,  N'Muốn đổi địa chỉ giao hàng', N'GiaoHang', N'TrungBinh', N'Tôi muốn đổi địa chỉ nhận hàng sang cơ quan vì ban ngày không có ai ở nhà.', NULL),
 (1.6,  N'Hỏi cách hiệu chuẩn máy đo huyết áp', N'SanPham', N'Thap', N'Máy đo huyết áp mua hôm trước có cần hiệu chuẩn định kỳ không, bao lâu một lần?', N'Dạ máy nên được kiểm tra độ chính xác 12 tháng một lần, anh/chị có thể mang máy tới chi nhánh để được kiểm tra miễn phí.'),
 (2.5,  N'Đơn giao chậm hơn dự kiến', N'GiaoHang', N'Cao', N'Đơn của tôi đã quá ngày dự kiến nhưng vẫn chưa nhận được hàng.', N'Dạ cửa hàng đã liên hệ đơn vị vận chuyển, đơn sẽ được giao trong hôm nay. Mong anh/chị thông cảm.'),
 (4.0,  N'Không đăng nhập được trên ứng dụng', N'TaiKhoan', N'TrungBinh', N'Tôi đăng nhập trên điện thoại báo sai mật khẩu dù trên web vẫn vào được.', N'Dạ anh/chị vui lòng cập nhật ứng dụng lên bản mới nhất rồi thử lại, nếu vẫn lỗi hãy dùng chức năng quên mật khẩu trên website.'),
 (6.0,  N'Thiếu sách hướng dẫn trong hộp', N'SanPham', N'Thap', N'Hộp máy xông mũi họng không có sách hướng dẫn tiếng Việt.', N'Dạ cửa hàng đã gửi bản hướng dẫn tiếng Việt qua email của anh/chị.'),
 (9.0,  N'Xuất hoá đơn công ty cho đơn đã đặt', N'DonHang', N'TrungBinh', N'Tôi quên chọn xuất hoá đơn GTGT khi đặt hàng, có thể bổ sung thông tin công ty không?', N'Dạ cửa hàng đã cập nhật thông tin xuất hoá đơn cho đơn hàng của anh/chị.'),
 (14.0, N'Hỏi về chương trình khuyến mãi', N'Khac', N'Thap', N'Chương trình giảm giá máy đo đường huyết còn áp dụng tới khi nào?', N'Dạ thời gian áp dụng của từng chương trình được ghi trong mục Ưu đãi trên website.'),
 (20.0, N'Hàng giao bị móp hộp', N'DonHang', N'Cao', N'Hộp sản phẩm bị móp khá nặng khi nhận, máy vẫn dùng được nhưng tôi lo ảnh hưởng.', N'Dạ cửa hàng đã kiểm tra, sản phẩm không bị ảnh hưởng. Nếu có lỗi trong 15 ngày anh/chị vẫn được đổi mới.'),
 (28.0, N'Đổi số điện thoại tài khoản', N'TaiKhoan', N'Thap', N'Tôi muốn đổi số điện thoại đăng ký tài khoản.', N'Dạ anh/chị có thể tự đổi trong mục Hồ sơ cá nhân, cửa hàng đã hướng dẫn chi tiết qua email.'),
 (37.0, N'Hỏi thời gian bảo hành nhiệt kế điện tử', N'SanPham', N'Thap', N'Nhiệt kế điện tử được bảo hành bao lâu?', N'Dạ thời hạn bảo hành của từng sản phẩm đã mua hiện trong mục Bảo hành & Đổi trả của tài khoản.'),
 (45.0, N'Thanh toán bị trừ tiền hai lần', N'ThanhToan', N'KhanCap', N'Tài khoản ngân hàng của tôi bị trừ tiền hai lần cho cùng một đơn.', N'Dạ cửa hàng đã hoàn lại khoản tiền bị trừ thừa, anh/chị vui lòng kiểm tra tài khoản trong 1-3 ngày làm việc.');

DECLARE @p int = 1;
WHILE @p <= (SELECT COUNT(*) FROM @phieu)
BEGIN
    DECLARE @pTao datetime = DATEADD(minute, -CAST((SELECT truoc FROM @phieu WHERE i = @p) * 1440 AS int), @bayGio);
    DECLARE @pKhach int = (SELECT TOP 1 UserId FROM #kh WHERE NgayTao < DATEADD(day, -1, @pTao) ORDER BY NEWID());
    DECLARE @pDon int = (SELECT TOP 1 OrderId FROM #don WHERE UserId = @pKhach AND NgayDat < @pTao ORDER BY NgayDat DESC);
    DECLARE @pLoai nvarchar(20) = (SELECT loai FROM @phieu WHERE i = @p);
    DECLARE @pTruoc float = (SELECT truoc FROM @phieu WHERE i = @p);
    DECLARE @pTT nvarchar(20) = CASE WHEN @pTruoc < 1 THEN N'Moi' WHEN @pTruoc < 3 THEN N'DangXuLy' WHEN @pTruoc < 7 THEN N'ChoKhachPhanHoi'
                                     WHEN @pTruoc < 21 THEN N'DaGiaiQuyet' ELSE N'DaDong' END;
    DECLARE @pTraLoi datetime = DATEADD(hour, 2 + ABS(CHECKSUM(NEWID())) % 10, @pTao);
    IF @pTraLoi > @bayGio SET @pTraLoi = DATEADD(minute, -5, @bayGio);

    INSERT SupportTickets (UserId, OrderId, ChuDe, LoaiVanDe, MucDoUuTien, TrangThai, NhanVienPhuTrachId, NgayTao, NgayCapNhat)
    SELECT @pKhach, CASE WHEN @pLoai IN (N'DonHang', N'GiaoHang', N'ThanhToan') THEN @pDon END, chuDe, loai, uuTien, @pTT,
           CASE WHEN @pTT = N'Moi' THEN NULL ELSE @nvXuLy END, @pTao, CASE WHEN nv IS NULL THEN @pTao ELSE @pTraLoi END
    FROM @phieu WHERE i = @p;
    DECLARE @tid int = SCOPE_IDENTITY();
    INSERT SupportMessages (TicketId, NguoiGuiId, LaNhanVien, NoiDung, NgayTao) SELECT @tid, @pKhach, 0, khach, @pTao FROM @phieu WHERE i = @p;
    INSERT SupportMessages (TicketId, NguoiGuiId, LaNhanVien, NoiDung, NgayTao) SELECT @tid, @nvXuLy, 1, nv, @pTraLoi FROM @phieu WHERE i = @p AND nv IS NOT NULL;
    SET @p += 1;
END

COMMIT;

SELECT N'Khách demo' muc, COUNT(*) so FROM #kh
UNION ALL SELECT N'Đơn hàng', COUNT(*) FROM #don
UNION ALL SELECT N'Đơn đã giao', COUNT(*) FROM #don WHERE TrangThai = N'DaGiao'
UNION ALL SELECT N'Doanh thu đã giao (triệu đồng)', CAST(SUM(o.TongTien) / 1000000 AS int) FROM Orders o JOIN #don d ON d.OrderId = o.OrderId WHERE d.TrangThai = N'DaGiao'
UNION ALL SELECT N'Đánh giá', COUNT(*) FROM Reviews r JOIN #kh k ON k.UserId = r.UserId
UNION ALL SELECT N'Yêu cầu bảo hành, đổi trả', COUNT(*) FROM WarrantyRequests w JOIN #kh k ON k.UserId = w.UserId
UNION ALL SELECT N'Phiếu hỗ trợ', COUNT(*) FROM SupportTickets t JOIN #kh k ON k.UserId = t.UserId
UNION ALL SELECT N'Hành vi', COUNT(*) FROM UserBehaviors b JOIN #kh k ON k.UserId = b.UserId;
