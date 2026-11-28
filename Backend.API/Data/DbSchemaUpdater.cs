using Microsoft.EntityFrameworkCore;
namespace Backend.API.Data;

// Database của nhóm được tạo từ file Database/CreateDatabase.sql (export từ SSMS) chứ không chạy EF migration,
// nên mỗi máy có thể đang dùng bản script cũ hơn code. Lớp này chạy lúc API khởi động và tự bổ sung
// các cột/bảng còn thiếu. Mọi câu lệnh đều kiểm tra trước nên chạy lại nhiều lần không sao.
public static class DbSchemaUpdater
{
    private static readonly string[] Scripts =
    {
        // Ngày giao thành công: căn cứ tính hạn đổi trả / bảo hành
        @"IF COL_LENGTH('dbo.Orders', 'NgayGiaoThanhCong') IS NULL
            ALTER TABLE dbo.Orders ADD NgayGiaoThanhCong datetime2(7) NULL;",

        @"IF COL_LENGTH('dbo.Orders', 'DiaChiGiao') IS NULL
            ALTER TABLE dbo.Orders ADD DiaChiGiao nvarchar(max) NULL;",

        @"IF COL_LENGTH('dbo.Reviews', 'HinhAnh') IS NULL
            ALTER TABLE dbo.Reviews ADD HinhAnh nvarchar(max) NULL;",

        @"IF COL_LENGTH('dbo.Products', 'HuongDanSuDung') IS NULL
            ALTER TABLE dbo.Products ADD HuongDanSuDung nvarchar(max) NULL;",
        @"IF COL_LENGTH('dbo.Products', 'HanSuDung') IS NULL
            ALTER TABLE dbo.Products ADD HanSuDung datetime2(7) NULL;",
        @"IF COL_LENGTH('dbo.Products', 'BaoHanhThang') IS NULL
            ALTER TABLE dbo.Products ADD BaoHanhThang int NOT NULL CONSTRAINT DF_Products_BaoHanhThang DEFAULT (0);",

        // Link ảnh copy từ web khác thường dài hơn 255 ký tự -> lỗi khi thêm sản phẩm
        @"IF COL_LENGTH('dbo.Products', 'HinhAnh') BETWEEN 1 AND 1999
            ALTER TABLE dbo.Products ALTER COLUMN HinhAnh nvarchar(1000) NULL;",
        @"IF COL_LENGTH('dbo.ProductImages', 'Url') BETWEEN 1 AND 1999
            ALTER TABLE dbo.ProductImages ALTER COLUMN Url nvarchar(1000) NOT NULL;",

        @"IF OBJECT_ID('dbo.UserAddresses', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.UserAddresses(
                UserAddressId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_UserAddresses PRIMARY KEY,
                UserId int NOT NULL CONSTRAINT FK_UserAddresses_Users_UserId REFERENCES dbo.Users(UserId) ON DELETE CASCADE,
                SDT nvarchar(max) NOT NULL,
                SoNhaTenDuong nvarchar(max) NOT NULL,
                TinhId int NOT NULL CONSTRAINT FK_UserAddresses_Tinh_TinhId REFERENCES dbo.Tinh(TinhId),
                PhuongXaId int NOT NULL CONSTRAINT FK_UserAddresses_PhuongXa_PhuongXaId REFERENCES dbo.PhuongXa(PhuongXaId),
                IsDefault bit NOT NULL);
          END",

        @"IF OBJECT_ID('dbo.WarrantyRequests', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.WarrantyRequests(
                RequestId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_WarrantyRequests PRIMARY KEY,
                UserId int NOT NULL CONSTRAINT FK_WarrantyRequests_Users_UserId REFERENCES dbo.Users(UserId),
                OrderDetailId int NOT NULL CONSTRAINT FK_WarrantyRequests_OrderDetails_OrderDetailId REFERENCES dbo.OrderDetails(OrderDetailId),
                LoaiYeuCau nvarchar(max) NOT NULL,
                VanDeGapPhai nvarchar(max) NOT NULL,
                MoTaChiTiet nvarchar(max) NOT NULL,
                TrangThai nvarchar(max) NOT NULL,
                LyDoTuChoi nvarchar(max) NULL,
                NgayTao datetime2(7) NOT NULL,
                NgayCapNhat datetime2(7) NULL);
          END",

        @"IF OBJECT_ID('dbo.WarrantyMedias', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.WarrantyMedias(
                MediaId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_WarrantyMedias PRIMARY KEY,
                RequestId int NOT NULL CONSTRAINT FK_WarrantyMedias_WarrantyRequests_RequestId REFERENCES dbo.WarrantyRequests(RequestId) ON DELETE CASCADE,
                FilePath nvarchar(max) NOT NULL,
                MediaType nvarchar(max) NOT NULL,
                NgayTao datetime2(7) NOT NULL);
          END",

        // CSKH: ghi chú nội bộ về khách hàng
        @"IF OBJECT_ID('dbo.CustomerNotes', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.CustomerNotes(
                NoteId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_CustomerNotes PRIMARY KEY,
                UserId int NOT NULL CONSTRAINT FK_CustomerNotes_Users_UserId REFERENCES dbo.Users(UserId) ON DELETE CASCADE,
                NhanVienId int NOT NULL CONSTRAINT FK_CustomerNotes_Users_NhanVienId REFERENCES dbo.Users(UserId),
                NoiDung nvarchar(2000) NOT NULL,
                NgayTao datetime2(7) NOT NULL);
            CREATE INDEX IX_CustomerNotes_UserId ON dbo.CustomerNotes(UserId);
          END",

        // CSKH: phiếu hỗ trợ + tin nhắn trong phiếu
        @"IF OBJECT_ID('dbo.SupportTickets', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.SupportTickets(
                TicketId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_SupportTickets PRIMARY KEY,
                UserId int NOT NULL CONSTRAINT FK_SupportTickets_Users_UserId REFERENCES dbo.Users(UserId),
                OrderId int NULL CONSTRAINT FK_SupportTickets_Orders_OrderId REFERENCES dbo.Orders(OrderId),
                ChuDe nvarchar(200) NOT NULL,
                LoaiVanDe nvarchar(30) NOT NULL,
                MucDoUuTien nvarchar(20) NOT NULL,
                TrangThai nvarchar(30) NOT NULL,
                NhanVienPhuTrachId int NULL CONSTRAINT FK_SupportTickets_Users_NhanVienPhuTrachId REFERENCES dbo.Users(UserId),
                NgayTao datetime2(7) NOT NULL,
                NgayCapNhat datetime2(7) NOT NULL);
            CREATE INDEX IX_SupportTickets_UserId ON dbo.SupportTickets(UserId);
            CREATE INDEX IX_SupportTickets_TrangThai ON dbo.SupportTickets(TrangThai);
          END",

        @"IF OBJECT_ID('dbo.SupportMessages', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.SupportMessages(
                MessageId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_SupportMessages PRIMARY KEY,
                TicketId int NOT NULL CONSTRAINT FK_SupportMessages_SupportTickets_TicketId REFERENCES dbo.SupportTickets(TicketId) ON DELETE CASCADE,
                NguoiGuiId int NOT NULL CONSTRAINT FK_SupportMessages_Users_NguoiGuiId REFERENCES dbo.Users(UserId),
                LaNhanVien bit NOT NULL,
                NoiDung nvarchar(4000) NOT NULL,
                NgayTao datetime2(7) NOT NULL);
            CREATE INDEX IX_SupportMessages_TicketId ON dbo.SupportMessages(TicketId);
          END",

        // CSKH: nhật ký chăm sóc sau mua (việc đã xử lý thì không hiện lại)
        @"IF OBJECT_ID('dbo.CareActivities', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.CareActivities(
                CareId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_CareActivities PRIMARY KEY,
                UserId int NOT NULL CONSTRAINT FK_CareActivities_Users_UserId REFERENCES dbo.Users(UserId),
                LoaiViec nvarchar(30) NOT NULL,
                ThamChieuId int NOT NULL,
                KetQua nvarchar(20) NOT NULL,
                GhiChu nvarchar(1000) NULL,
                NhanVienId int NOT NULL CONSTRAINT FK_CareActivities_Users_NhanVienId REFERENCES dbo.Users(UserId),
                NgayThucHien datetime2(7) NOT NULL);
            CREATE INDEX IX_CareActivities_LoaiViec_ThamChieuId ON dbo.CareActivities(LoaiViec, ThamChieuId);
          END",

        // Đa chi nhánh: chi nhánh 1 là cửa hàng hiện có, toàn bộ tồn kho/đơn cũ thuộc chi nhánh này
        @"IF OBJECT_ID('dbo.ChiNhanh', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.ChiNhanh(
                ChiNhanhId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ChiNhanh PRIMARY KEY,
                TenChiNhanh nvarchar(200) NOT NULL,
                DiaChi nvarchar(500) NULL,
                SDT nvarchar(20) NULL,
                TrangThai nvarchar(20) NOT NULL,
                NgayTao datetime2(7) NOT NULL);
            SET IDENTITY_INSERT dbo.ChiNhanh ON;
            INSERT dbo.ChiNhanh(ChiNhanhId, TenChiNhanh, DiaChi, SDT, TrangThai, NgayTao)
            VALUES (1, N'Chi nhánh 1 - Trụ sở chính', N'123 Đường Y Tế, Quận 1, TP.HCM', N'19001234', N'HoatDong', SYSDATETIME());
            SET IDENTITY_INSERT dbo.ChiNhanh OFF;
          END",
        @"IF COL_LENGTH('dbo.Inventory', 'ChiNhanhId') IS NULL
            ALTER TABLE dbo.Inventory ADD ChiNhanhId int NOT NULL
                CONSTRAINT DF_Inventory_ChiNhanhId DEFAULT (1)
                CONSTRAINT FK_Inventory_ChiNhanh_ChiNhanhId REFERENCES dbo.ChiNhanh(ChiNhanhId);",
        // Mỗi sản phẩm chỉ có một dòng tồn kho tại mỗi chi nhánh (bỏ qua nếu dữ liệu cũ đang bị trùng)
        @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Inventory_ProductId_ChiNhanhId' AND object_id = OBJECT_ID('dbo.Inventory'))
            AND NOT EXISTS (SELECT 1 FROM dbo.Inventory GROUP BY ProductId, ChiNhanhId HAVING COUNT(*) > 1)
            CREATE UNIQUE INDEX IX_Inventory_ProductId_ChiNhanhId ON dbo.Inventory(ProductId, ChiNhanhId);",
        @"IF COL_LENGTH('dbo.Orders', 'ChiNhanhId') IS NULL
            ALTER TABLE dbo.Orders ADD ChiNhanhId int NULL
                CONSTRAINT FK_Orders_ChiNhanh_ChiNhanhId REFERENCES dbo.ChiNhanh(ChiNhanhId);",
        @"UPDATE dbo.Orders SET ChiNhanhId = 1 WHERE ChiNhanhId IS NULL;",
        @"IF COL_LENGTH('dbo.Users', 'ChiNhanhId') IS NULL
            ALTER TABLE dbo.Users ADD ChiNhanhId int NULL
                CONSTRAINT FK_Users_ChiNhanh_ChiNhanhId REFERENCES dbo.ChiNhanh(ChiNhanhId);",
        @"IF COL_LENGTH('dbo.Products', 'MaSP') IS NULL
            ALTER TABLE dbo.Products ADD MaSP nvarchar(50) NULL;",
        @"UPDATE dbo.Products SET MaSP = CONCAT('SP', RIGHT(CONCAT('0000', ProductId), 4)) WHERE MaSP IS NULL OR MaSP = '';",
        @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Products_MaSP' AND object_id = OBJECT_ID('dbo.Products'))
            CREATE UNIQUE INDEX IX_Products_MaSP ON dbo.Products(MaSP) WHERE MaSP IS NOT NULL;",
        @"IF OBJECT_ID('dbo.LichSuNhapKho', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.LichSuNhapKho(
                LichSuNhapKhoId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_LichSuNhapKho PRIMARY KEY,
                ChiNhanhId int NOT NULL CONSTRAINT FK_LichSuNhapKho_ChiNhanh_ChiNhanhId REFERENCES dbo.ChiNhanh(ChiNhanhId),
                NguoiNhapId int NOT NULL CONSTRAINT FK_LichSuNhapKho_Users_NguoiNhapId REFERENCES dbo.Users(UserId),
                TenFile nvarchar(260) NOT NULL,
                CheDo nvarchar(20) NOT NULL,
                SoDongTonKho int NOT NULL,
                SoSanPhamMoi int NOT NULL,
                SoDanhMucMoi int NOT NULL,
                NgayNhap datetime2(7) NOT NULL);
            CREATE INDEX IX_LichSuNhapKho_ChiNhanhId ON dbo.LichSuNhapKho(ChiNhanhId);
          END",

        // Mã giảm giá được tính ở server và lưu vào đơn
        @"IF COL_LENGTH('dbo.Orders', 'PromotionId') IS NULL
            ALTER TABLE dbo.Orders ADD PromotionId int NULL
                CONSTRAINT FK_Orders_Promotions_PromotionId REFERENCES dbo.Promotions(PromotionId) ON DELETE SET NULL;",
        @"IF COL_LENGTH('dbo.Orders', 'SoTienGiam') IS NULL
            ALTER TABLE dbo.Orders ADD SoTienGiam decimal(18,0) NOT NULL CONSTRAINT DF_Orders_SoTienGiam DEFAULT (0);",

        // Ghi chú xử lý của admin cho yêu cầu bảo hành / đổi trả (khách xem được)
        @"IF COL_LENGTH('dbo.WarrantyRequests', 'GhiChuXuLy') IS NULL
            ALTER TABLE dbo.WarrantyRequests ADD GhiChuXuLy nvarchar(1000) NULL;",

        // Hoá đơn GTGT: thông tin người mua + số hoá đơn cấp khi giao hàng
        @"IF COL_LENGTH('dbo.Orders', 'XuatHoaDon') IS NULL
            ALTER TABLE dbo.Orders ADD
                XuatHoaDon bit NOT NULL CONSTRAINT DF_Orders_XuatHoaDon DEFAULT (0),
                LoaiNguoiMuaHD nvarchar(20) NULL,
                TenNguoiMuaHD nvarchar(200) NULL,
                MaSoThueHD nvarchar(20) NULL,
                DiaChiHD nvarchar(500) NULL,
                KyHieuHoaDon nvarchar(10) NULL,
                SoHoaDon int NULL,
                NgayLapHoaDon datetime2(7) NULL;",
        // Đơn đã giao trước khi có tính năng: cấp số hoá đơn theo thứ tự ngày giao trong từng năm (ký hiệu mặc định ...TME)
        @"WITH x AS (
            SELECT OrderId, COALESCE(NgayGiaoThanhCong, NgayDat) AS Ngay,
                   CONCAT('C', RIGHT(CAST(YEAR(COALESCE(NgayGiaoThanhCong, NgayDat)) AS varchar(4)), 2), 'TME') AS KyHieu,
                   ROW_NUMBER() OVER (PARTITION BY YEAR(COALESCE(NgayGiaoThanhCong, NgayDat)) ORDER BY COALESCE(NgayGiaoThanhCong, NgayDat), OrderId) AS Stt
            FROM dbo.Orders WHERE TrangThai = 'DaGiao' AND SoHoaDon IS NULL)
          UPDATE o SET KyHieuHoaDon = x.KyHieu, NgayLapHoaDon = x.Ngay,
                 SoHoaDon = x.Stt + ISNULL((SELECT MAX(o2.SoHoaDon) FROM dbo.Orders o2 WHERE o2.KyHieuHoaDon = x.KyHieu), 0)
          FROM dbo.Orders o JOIN x ON x.OrderId = o.OrderId;",
        @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Orders_KyHieu_SoHoaDon' AND object_id = OBJECT_ID('dbo.Orders'))
            CREATE UNIQUE INDEX UX_Orders_KyHieu_SoHoaDon ON dbo.Orders(KyHieuHoaDon, SoHoaDon) WHERE SoHoaDon IS NOT NULL;",
        // Tách số định danh của người mua cá nhân ra khỏi cột MST, thêm email nhận hoá đơn
        @"IF COL_LENGTH('dbo.Orders', 'SoDinhDanhHD') IS NULL
            ALTER TABLE dbo.Orders ADD SoDinhDanhHD nvarchar(12) NULL, EmailHD nvarchar(254) NULL;",
        @"UPDATE dbo.Orders SET SoDinhDanhHD = MaSoThueHD, MaSoThueHD = NULL
          WHERE LoaiNguoiMuaHD = 'CaNhan' AND MaSoThueHD IS NOT NULL AND SoDinhDanhHD IS NULL;",

        // Dọn danh mục cấp 3 rỗng(tạo nhầm khi API chưa chặn quá 2 cấp; giao diện không hiển thị được).
        // Chỉ xoá danh mục không có sản phẩm và không có con, để danh mục cấp 2 phía trên trở lại là danh mục cuối.
        @"DELETE c FROM dbo.Categories c
          WHERE EXISTS (SELECT 1 FROM dbo.Categories cha WHERE cha.CategoryId = c.DanhMucChaId AND cha.DanhMucChaId IS NOT NULL)
            AND NOT EXISTS (SELECT 1 FROM dbo.Products p WHERE p.CategoryId = c.CategoryId)
            AND NOT EXISTS (SELECT 1 FROM dbo.Categories con WHERE con.DanhMucChaId = c.CategoryId);",

        // Ràng buộc dữ liệu ở mức DB (lớp bảo vệ cuối, kể cả khi ai đó sửa thẳng DB hoặc code quên kiểm tra).
        // Chỉ thêm khi dữ liệu hiện có đã hợp lệ, để API vẫn khởi động được trên máy có dữ liệu cũ bị lỗi.
        @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Users_Email' AND object_id = OBJECT_ID('dbo.Users'))
            AND NOT EXISTS (SELECT 1 FROM dbo.Users GROUP BY Email HAVING COUNT(*) > 1)
            CREATE UNIQUE INDEX UX_Users_Email ON dbo.Users(Email);",
        // Đánh giá trùng (cùng khách, cùng sản phẩm) do dữ liệu mẫu cũ và lỗi bấm gửi 2 lần: giữ bản mới nhất,
        // nếu không thì chỉ mục duy nhất ngay bên dưới không bao giờ tạo được
        @"DELETE r FROM dbo.Reviews r
          WHERE EXISTS (SELECT 1 FROM dbo.Reviews x WHERE x.UserId = r.UserId AND x.ProductId = r.ProductId AND x.ReviewId > r.ReviewId);",
        @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Reviews_UserId_ProductId' AND object_id = OBJECT_ID('dbo.Reviews'))
            AND NOT EXISTS (SELECT 1 FROM dbo.Reviews GROUP BY UserId, ProductId HAVING COUNT(*) > 1)
            CREATE UNIQUE INDEX UX_Reviews_UserId_ProductId ON dbo.Reviews(UserId, ProductId);",
        @"IF OBJECT_ID('CK_Reviews_SoSao', 'C') IS NULL AND NOT EXISTS (SELECT 1 FROM dbo.Reviews WHERE SoSao NOT BETWEEN 1 AND 5)
            ALTER TABLE dbo.Reviews ADD CONSTRAINT CK_Reviews_SoSao CHECK (SoSao BETWEEN 1 AND 5);",
        @"IF OBJECT_ID('CK_Products_Gia', 'C') IS NULL AND NOT EXISTS (SELECT 1 FROM dbo.Products WHERE Gia < 0 OR BaoHanhThang < 0)
            ALTER TABLE dbo.Products ADD CONSTRAINT CK_Products_Gia CHECK (Gia >= 0 AND BaoHanhThang >= 0);",
        @"IF OBJECT_ID('CK_Inventory_SoLuong', 'C') IS NULL AND NOT EXISTS (SELECT 1 FROM dbo.Inventory WHERE SoLuongTon < 0 OR SoLuongToiThieu < 0)
            ALTER TABLE dbo.Inventory ADD CONSTRAINT CK_Inventory_SoLuong CHECK (SoLuongTon >= 0 AND SoLuongToiThieu >= 0);",
        @"IF OBJECT_ID('CK_Promotions_HopLe', 'C') IS NULL
            AND NOT EXISTS (SELECT 1 FROM dbo.Promotions WHERE PhanTramGiam NOT BETWEEN 0 AND 100 OR NgayKetThuc < NgayBatDau)
            ALTER TABLE dbo.Promotions ADD CONSTRAINT CK_Promotions_HopLe CHECK (PhanTramGiam BETWEEN 0 AND 100 AND NgayKetThuc >= NgayBatDau);",
        @"IF OBJECT_ID('CK_OrderDetails_SoLuong', 'C') IS NULL AND NOT EXISTS (SELECT 1 FROM dbo.OrderDetails WHERE SoLuong <= 0 OR DonGia < 0)
            ALTER TABLE dbo.OrderDetails ADD CONSTRAINT CK_OrderDetails_SoLuong CHECK (SoLuong > 0 AND DonGia >= 0);",
        @"IF OBJECT_ID('CK_Orders_Tien', 'C') IS NULL AND NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE TongTien < 0 OR SoTienGiam < 0)
            ALTER TABLE dbo.Orders ADD CONSTRAINT CK_Orders_Tien CHECK (TongTien >= 0 AND SoTienGiam >= 0);",
        @"IF OBJECT_ID('CK_Events_Ngay', 'C') IS NULL AND NOT EXISTS (SELECT 1 FROM dbo.Events WHERE NgayKetThuc < NgayBatDau)
            ALTER TABLE dbo.Events ADD CONSTRAINT CK_Events_Ngay CHECK (NgayKetThuc >= NgayBatDau);",

        // Thông báo trạng thái đơn hàng cho khách (chuông thông báo trên web, app)
        @"IF OBJECT_ID('dbo.Notifications', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.Notifications(
                NotificationId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
                UserId int NOT NULL CONSTRAINT FK_Notifications_Users_UserId REFERENCES dbo.Users(UserId) ON DELETE CASCADE,
                OrderId int NULL CONSTRAINT FK_Notifications_Orders_OrderId REFERENCES dbo.Orders(OrderId),
                TieuDe nvarchar(200) NOT NULL,
                NoiDung nvarchar(1000) NOT NULL,
                DaDoc bit NOT NULL CONSTRAINT DF_Notifications_DaDoc DEFAULT (0),
                NgayTao datetime2(7) NOT NULL);
            CREATE INDEX IX_Notifications_UserId_DaDoc ON dbo.Notifications(UserId, DaDoc);
          END",
        // Thông báo về yêu cầu bảo hành / đổi trả: lưu mã yêu cầu để bấm vào mở đúng yêu cầu
        @"IF COL_LENGTH('dbo.Notifications', 'WarrantyRequestId') IS NULL
            ALTER TABLE dbo.Notifications ADD WarrantyRequestId int NULL;",

        // Khoá lạc quan: SQL Server tự tăng rowversion mỗi lần cập nhật dòng, EF so sánh khi lưu
        // để phát hiện hai người cùng sửa một bản ghi (người lưu sau nhận lỗi 409 thay vì ghi đè)
        @"IF COL_LENGTH('dbo.Products', 'RowVersion') IS NULL
            ALTER TABLE dbo.Products ADD RowVersion rowversion NOT NULL;",
        @"IF COL_LENGTH('dbo.Users', 'RowVersion') IS NULL
            ALTER TABLE dbo.Users ADD RowVersion rowversion NOT NULL;",

        // Ảnh img_1..img_36 từng bị gán lệch (sản phẩm N lấy ảnh img_N nhưng file img_N là sản phẩm khác).
        // Chỉ sửa khi ảnh vẫn đúng là giá trị lệch cũ, nên ảnh đã được admin đổi tay sẽ không bị đè.
        // NULL = không có file ảnh đúng (các xe lăn, Accutrend Plus) -> hiện ảnh mặc định thay vì ảnh sai.
        @"UPDATE p SET HinhAnh = v.Moi
          FROM dbo.Products p
          JOIN (VALUES
            (1, '/images/products/img_1.webp', '/images/products/img_6.webp'),
            (2, '/images/products/img_2.jpeg', '/images/products/img_10.webp'),
            (3, '/images/products/img_3.webp', '/images/products/img_13.jpg'),
            (4, '/images/products/img_4.jpeg', '/images/products/img_30.webp'),
            (5, '/images/products/img_5.webp', '/images/products/img_14.webp'),
            (6, '/images/products/img_6.webp', '/images/products/img_9.webp'),
            (7, '/images/products/img_7.webp', '/images/products/img_26.webp'),
            (8, '/images/products/img_8.webp', '/images/products/img_22.jpg'),
            (9, '/images/products/img_9.webp', '/images/products/img_5.webp'),
            (10, '/images/products/img_10.webp', '/images/products/img_23.jpg'),
            (11, '/images/products/img_11.webp', '/images/products/img_16.jpg'),
            (12, '/images/products/img_12.webp', '/images/products/img_25.png'),
            (13, '/images/products/img_13.jpg', NULL),
            (14, '/images/products/img_14.webp', NULL),
            (15, '/images/products/img_15.jpg', NULL),
            (16, '/images/products/img_16.jpg', '/images/products/img_28.jpg'),
            (17, '/images/products/img_17.png', '/images/products/img_35.jpg'),
            (18, '/images/products/img_18.jpg', '/images/products/img_11.webp'),
            (19, '/images/products/img_19.png', '/images/products/img_32.jpg'),
            (20, '/images/products/img_20.jpg', '/images/products/img_4.jpeg'),
            (21, '/images/products/img_21.png', '/images/products/img_1.webp'),
            (22, '/images/products/img_22.jpg', '/images/products/img_19.png'),
            (23, '/images/products/img_23.jpg', '/images/products/img_21.png'),
            (24, '/images/products/img_24.jpg', '/images/products/img_34.jpg'),
            (25, '/images/products/img_25.png', '/images/products/img_15.jpg'),
            (26, '/images/products/img_26.webp', NULL),
            (27, '/images/products/img_27.jpg', '/images/products/img_3.webp'),
            (28, '/images/products/img_28.jpg', '/images/products/img_24.jpg'),
            (29, '/images/products/img_29.jpg', '/images/products/img_27.jpg'),
            (30, '/images/products/img_30.webp', '/images/products/img_18.jpg'),
            (31, '/images/products/img_31.webp', '/images/products/img_17.png'),
            (32, '/images/products/img_32.jpg', '/images/products/img_33.webp'),
            (33, '/images/products/img_33.webp', '/images/products/img_36.jpg'),
            (34, '/images/products/img_34.jpg', '/images/products/img_31.webp'),
            (35, '/images/products/img_35.jpg', '/images/products/img_20.jpg'),
            (36, '/images/products/img_36.jpg', '/images/products/img_7.webp')
          ) v(ProductId, Cu, Moi) ON p.ProductId = v.ProductId AND p.HinhAnh = v.Cu;",
        // Ảnh thật cho 4 sản phẩm không có file đúng ở trên; chỉ điền khi còn trống để không đè ảnh admin đã tải
        @"UPDATE p SET HinhAnh = v.Anh
          FROM dbo.Products p
          JOIN (VALUES
            (13, 'https://images.dlf.org.uk/mee/products/full/0114138-0109535-31356.jpg'),
            (14, 'https://meddeygo.com/cdn/shop/files/electric_wheelchair.webp?v=1790770018'),
            (15, 'https://images.globalindustrial.com/images/pdp/DML_EXP19RD.webp?t=1793371734000'),
            (26, 'https://cdn.shopify.com/s/files/1/0012/8440/7394/products/accutrend-plus-system-accutrend-29191671906402.jpg?v=1673995751')
          ) v(ProductId, Anh) ON p.ProductId = v.ProductId AND (p.HinhAnh IS NULL OR p.HinhAnh = '');",
        // Ảnh đã tách nền (nền xám/xanh làm lệch tông với các ô màu ở trang chủ); Vglove dùng ảnh hộp nền trắng thay ảnh banner
        @"UPDATE p SET HinhAnh = v.Moi
          FROM dbo.Products p
          JOIN (VALUES
            (17, '/images/products/img_35.jpg', '/images/products/img_35_tn.png'),
            (27, '/images/products/img_3.webp', '/images/products/img_3_tn.png'),
            (22, '/images/products/img_19.png', '/images/products/img_12.webp')
          ) v(ProductId, Cu, Moi) ON p.ProductId = v.ProductId AND p.HinhAnh = v.Cu;",
        // Đai bầu Art 5400 chưa có ảnh nào
        @"UPDATE dbo.Products SET HinhAnh = 'http://ephysio.com.au/cdn/shop/files/0008104_maternity-belt.png?v=1752471906&width=1200'
          WHERE ProductId = 56 AND (HinhAnh IS NULL OR HinhAnh = '');",
        // Ảnh phụ (thư viện ảnh trang chi tiết) cho các sản phẩm chưa có ảnh phụ nào, để mọi sản phẩm hiển thị đồng bộ.
        // Chỉ thêm cho sản phẩm đang có 0 ảnh phụ -> chạy lại không bị nhân đôi, không đụng ảnh admin đã thêm
        @"DECLARE @Trong TABLE (ProductId int PRIMARY KEY);
          INSERT @Trong SELECT p.ProductId FROM dbo.Products p
            WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductImages i WHERE i.ProductId = p.ProductId);
          INSERT dbo.ProductImages (ProductId, Url, IsMain)
          SELECT v.ProductId, v.Url, 0
          FROM (VALUES
            (1, 'https://media.meta.vn/Data/image/2018/08/16/may-do-huyet-ap-bap-tay-omron-hem-7120-cau-tao.jpg'),
            (1, 'https://media.meta.vn/Data/image/2018/08/16/may-do-huyet-ap-bap-tay-omron-hem-7120-cuon-bit.jpg'),
            (1, 'https://media.meta.vn/Data/image/2020/02/10/may-do-huyet-ap-bap-tay-omron-hem-7120.jpg'),
            (2, 'https://product.hstatic.net/200000480647/product/w70-4__1__2e7e01d3f19e49849511cd697a325318.jpg'),
            (2, 'https://bizweb.dktcdn.net/thumb/1024x1024/100/419/904/products/5c272d4880ab76d6e676883fd6e8e4f0.jpg?v=1719472153003'),
            (2, 'https://cdn.chiaki.vn/unsafe/0x960/left/top/smart/filters:quality(75)/https://chiaki.vn/upload/product/2024/02/may-do-huyet-ap-co-tay-microlife-w3-comfort-65dfe91374d70-29022024091651.png'),
            (3, 'https://m.media-amazon.com/images/I/71K+u0KDFrL.jpg'),
            (3, 'https://res.cloudinary.com/beurer/image/upload/w_1200,h_630,f_auto/v1737450624/stibo-live/BM26-2017.jpg'),
            (3, 'https://aljawaher.online/cdn/shop/files/152853018_4a011e12-6d00-45de-ac80-c10640b41dcc.jpg?v=1763638572'),
            (4, 'https://discountchemist.com.au/wp-content/uploads/2026/02/13352.png'),
            (4, 'https://5.imimg.com/data5/SELLER/Default/2026/4/597325600/HG/XN/LH/16509949/rossmax-x3-blood-pressure-monitor-1000x1000.jpg'),
            (4, 'https://5.imimg.com/data5/SELLER/Default/2026/4/597325895/HZ/GY/LP/16509949/rossmax-x3-blood-pressure-monitor-1000x1000.webp'),
            (5, 'https://media.meta.vn/Data/image/2016/09/06/nhiet-ke-dien-tu-omron-mc-246-nuoc.jpg'),
            (5, 'https://media.meta.vn/Data/image/2016/09/06/nhiet-ke-dien-tu-omron-mc-246-tre.jpg'),
            (5, 'https://media.meta.vn/Data/image/2016/09/06/nhiet-ke-dien-tu-omron-mc-246-tay.jpg'),
            (6, 'https://media.meta.vn/Data/image/2019/06/01/nhiet-ke-dien-tu-hong-ngoai-microlife-nc200-2.jpg'),
            (6, 'https://media.meta.vn/Data/image/2019/06/01/nhiet-ke-dien-tu-hong-ngoai-microlife-nc200-3.jpg'),
            (6, 'https://media.meta.vn/Data/image/2019/05/07/nhiet-ke-dien-tu-hong-ngoai-microlife-nc200-la.jpg'),
            (7, 'https://media.meta.vn/Data/image/2016/02/23/nhiet-ke-beurer-FT09-mau.jpg'),
            (7, 'https://media.meta.vn/Data/image/2020/03/03/nhiet-ke-dien-tu-dau-cung-beurer-ft09.jpg'),
            (8, 'https://www.swiftermall.com/5000-large_default/accu-chek-active-blood-sugar-monitor-trusted-glucometer.jpg'),
            (8, 'https://5.imimg.com/data5/WT/RC/DJ/SELLER-109350176/accu-chek-active-blood-glucose-meter-kit-with-10-strips-free.jpg'),
            (8, 'https://www.swiftermall.com/4999-large_default/accu-chek-active-blood-sugar-monitor-trusted-glucometer.jpg'),
            (9, 'https://media.meta.vn/Data/image/2019/02/22/may-do-duong-huyet-on-call-plus-hop-bo-sp.jpg'),
            (9, 'https://media.meta.vn/Data/image/2019/02/22/may-do-duong-huyet-on-call-plus-man-hinh.jpg'),
            (9, 'https://media.meta.vn/Data/image/2019/02/22/may-do-duong-huyet-on-call-plus-tui-dung.jpg'),
            (10, 'https://image.made-in-china.com/318f0j00NQHGCAozaLgR/BGM-101-3-mp4.webp'),
            (10, 'https://www.wedocareu.com/images/blood_glucose_meters/20240627123524639-code-e8d971f1.png'),
            (10, 'https://product.hstatic.net/200000848145/product/bgm-101_vo_hop_2c2c9f4623ec40ca8ffe4338f3a6f8c6_master.jpg'),
            (11, 'https://store.medi-care.com.my/wp-content/uploads/2025/02/5620-1000x1000-1-Standard.jpg'),
            (11, 'https://m.media-amazon.com/images/I/61iAUIqQpoL._SL1000_.jpg'),
            (11, 'https://www.brightway.pk/cdn/shop/products/LittmannClassicIIIPlum58316.jpg?v=1679049771'),
            (12, 'https://down-my.img.susercontent.com/file/my-11134207-7r992-lmiaym1rlspib6'),
            (12, 'https://kamalmedicalbooks.com/wp-content/uploads/2026/05/spirit-P.jpg'),
            (12, 'https://ellir.my/wp-content/uploads/2023/01/EB04C432-EA5A-46A9-82CA-4AA616A35D1D.jpeg'),
            (13, 'https://www.wheelchairslightweight.co.uk/wp-content/uploads/2016/12/excel-g5-modular-comfort.jpg'),
            (13, 'https://www.uk-wheelchairs.co.uk/media/catalog/product/cache/207e23213cf636ccdef205098cf3c8a3/e/x/excel_g5_modular_kids_blue.jpg'),
            (13, 'http://excelwheelchairs.com/wp-content/uploads/2015/01/Excel-G5-Classic-TR.jpg'),
            (14, 'https://storage.yuwell-thailand.com/img/product/image_news_wg2xzxnjBAFt.jpg'),
            (14, 'https://okmedical.com.mt/wp-content/uploads/2025/08/yuwell_D130AL_Power_Wheelchair_Electric__2_.jpg'),
            (14, 'https://spagat.eu/wp-content/uploads/2026/01/yuwell-electric-wheelchair-d130gl-10758-1769412435.jpg'),
            (15, 'https://m.media-amazon.com/images/I/71XiEeOhILL._AC_SL1500_.jpg'),
            (15, 'http://site.ambercity.com/images/dr/lightweight-expedition-transport-wheelchair-with-hand-brakes-exp19ltrd-drive-medical-3.jpg'),
            (15, 'https://m.media-amazon.com/images/I/81CPsvM3TeL._AC_SL1500_.jpg'),
            (16, 'https://5.imimg.com/data5/SELLER/Default/2023/3/296441342/KB/SV/HS/29929353/siemens-bte-motion-p-sp-2px-hearing-aid-1000x1000.jpg'),
            (16, 'https://5.imimg.com/data5/SELLER/Default/2023/10/352529374/OP/KM/OT/181946078/siemens-motion-sp-1px-bte-hearing-aid-1000x1000.png'),
            (16, 'https://5.imimg.com/data5/SELLER/Default/2026/3/594190993/HF/OV/JC/159228319/signia-motion-bte-x-hearing-aid-1000x1000.jpg'),
            (17, 'https://media.meta.vn/Data/image/2017/07/06/may-tro-thinh-beurer-ha20-hop.jpg'),
            (17, 'https://media.meta.vn/Data/image/2017/07/06/may-tro-thinh-beurer-ha20-su-dung.jpg'),
            (17, 'https://media.meta.vn/Data/image/2017/07/06/may-tro-thinh-beurer-ha20-nut-tai.jpg'),
            (18, 'https://i5.walmartimages.com/seo/MPM-Forearm-Crutches-1-Pair-Adjustable-with-Handle-Pad-Heavy-Duty-for-Standard-and-Tall-Adults-Lightweight-Aluminum-Mobility-Aid-Arm-Crutches_01a562d1-af13-4348-b906-1b0134f797a3.21d4b977fbf53360b968cd08063ef55c.jpeg?odnHeight=573&odnWidth=573&odnBg=FFFFFF'),
            (18, 'https://caremax.co.za/cdn/shop/files/0vfnrs7g_aac67acf-2ffc-4746-aaba-2b5e952e1f63.png?v=1736246327'),
            (18, 'https://m.media-amazon.com/images/I/51I3XtKwqcL.jpg'),
            (19, 'http://product.hstatic.net/200000410305/product/473213e5a43845558670dceaf5b059e3_dae1e9308b874fe8af5b74c0ff4bfd16_grande.png'),
            (19, 'https://bizweb.dktcdn.net/thumb/1024x1024/100/415/076/products/img-20190823-092009-custom-custom.jpg?v=1702097621910'),
            (19, 'https://bizweb.dktcdn.net/thumb/grande/100/114/864/products/nang1.jpg?v=1578534822087'),
            (20, 'https://thanhtrucmed.com/wp-content/uploads/2023/07/biomeq-mask-2.jpg'),
            (20, 'https://www.pharmart.vn/images/product/origin/khau-trang-y-te-khang-khuan-biomeq-mask-4-lop-nguoi-lon-gia-tot-6569b014b6abd.jpg'),
            (20, 'https://thanhtrucmed.com/wp-content/uploads/2023/07/biomeq-mask-3-768x768.jpg'),
            (21, 'https://img.tradewheel.com/uploads/images/products/2/9/0640070001585951181-3m-n95-1860-particul.jpeg?rsize=1&w=300&h='),
            (21, 'https://cdn-881a96c5-a77b871b.commercebuild.com/cc4f36859b36f89f85924102baef24a3/contents/3551860/3M_N95_Particulate_Healthcare_Respirator,_1860,_Size_Standard.jpg'),
            (21, 'https://5.imimg.com/data5/JJ/FK/ZW/GLADMIN-257810/3m-safety-1860-n95-particulate-respirator-and-surgical-mask.jpg'),
            (22, 'https://product.hstatic.net/200000033050/product/gang-tay-vglove-nitrile_4e70a201f9c946058ac9257662a65ea2_1024x1024.jpg'),
            (22, 'https://fact-depot.com/tmp/cache/images/_thumbs/720x720/media/product/18470/Gang-tay-y-te-VGLOVE-Nitrile-4.0g-xanh-size-M-hop-.png'),
            (22, 'https://down-vn.img.susercontent.com/file/vn-11134207-7ras8-m2mjwprh21fecb'),
            (23, 'https://imgcdn.thitruongsi.com/tts/rs:fill:600:0:1:1/g:sm/plain/file:/product/2023/08/21/03cc23a0-3fd8-11ee-8466-bfeda3dc5b1f.jpg'),
            (23, 'https://down-vn.img.susercontent.com/file/vn-11134207-7ras8-m2kqmdh8vzly26'),
            (23, 'https://down-vn.img.susercontent.com/file/vn-11134207-7ras8-m0r441ya6ui541'),
            (24, 'https://thanhtrucmed.com/wp-content/uploads/2022/07/Bong-gon-y-te-quick-nurse-1kg.jpg'),
            (24, 'https://down-vn.img.susercontent.com/file/vn-11134207-7r98o-llptmwh381y7b3'),
            (24, 'http://pharmo.vn/wp-content/uploads/2025/04/00500742_bong_y_te_quick_nurse_25g_2716_62b3_large_61ba07efb7.jpg'),
            (25, 'https://down-vn.img.susercontent.com/file/07d7cdf3bf03b39e4e2fae6a94269111'),
            (25, 'https://drive.gianhangvn.com/image/007-x-2-555928j18698.jpg'),
            (25, 'https://down-vn.img.susercontent.com/file/vn-11134207-7ras8-m377dnpk123w28'),
            (26, 'https://cdn11.bigcommerce.com/s-rihs34rpvk/images/stencil/1160x1160/products/71814/122924/RCH-05346754160__78343.1646761479.jpg?c=1'),
            (26, 'https://www.snzwebstore.com/media/catalog/product/cache/1/image/1800x/040ec09b1e35df139433887a97daa66f/a/c/accu_mtr_1.jpg'),
            (26, 'https://tigermedical.com/cdn/shop/files/ROC5346754160-20160820-134025-347_1111x896.jpg?v=1721775994'),
            (27, 'https://paltry-paradoxure.transforms.svdcdn.com/production/general/Images/Products/QuikRead-go/CRP/crp_open.jpg?w=1200&h=675&q=90&auto=format&fit=crop&dm=1730365206&s=713ae61362f206d4b6f2b8d489af8145'),
            (27, 'https://paltry-paradoxure.transforms.svdcdn.com/production/general/Images/Products/QuikRead-go-Plus/QuikRead-go-Plus-for-point-of-care_Aidian.png?w=992&h=879&q=82&auto=format&fit=crop&dm=1719574218&s=0d29ccbefe2a67c25207c142d554d40d'),
            (27, 'https://hayatiq.com/wp-content/uploads/2024/03/aidian-quikread-go-easycrp-starter-paket.jpg'),
            (28, 'https://a0-static.micyjz.com/cloud/poBpnKlnRlkSjknljljpj/4.jpg'),
            (28, 'https://simbalaboratories.com/wp-content/uploads/2025/02/image56-768x1098.png'),
            (28, 'https://www.allprocorporation.com/UploadFiles/2018070948263805.jpg'),
            (29, 'https://www.dinolite.us/wp-content/uploads/AF3113T.png'),
            (29, 'https://www.dino-lite.co.id/wp-content/uploads/2023/01/AM73515MT8A-copy.png'),
            (29, 'https://www.dinolite.us/wp-content/uploads/AM3111.png'),
            (30, 'https://meta.vn/Data/Image/2024/06/05/giuong-benh-nhan-3-tay-quay-co-bo-gbm-094-8.jpg'),
            (30, 'https://www.lucass.net.vn/data/ck/images/giuong-benh-nhan-3-tay-quay-ha-chan-lucass-gb-c31-1708228320.png'),
            (30, 'https://product.hstatic.net/1000037966/product/screenshot-1721962316670_3c62c45235cc4cdcaf6a0e94fe7ef7dd_large.png'),
            (31, 'https://bizweb.dktcdn.net/100/438/564/files/3-28a20028-75c8-4915-8c77-775db5403822.png?v=1686317820849'),
            (31, 'https://meditop.com.vn/uploads/images/anh-san-pham/giuong-benh-2-tay-quay(1).jpg'),
            (31, 'https://meditop.com.vn/uploads/images/giuong-benh-nhan-2-tay-quay-1-.jpg'),
            (32, 'https://haninox.com/media/upload/sanpham/5dc6daada82fcc3c790e.jpg'),
            (32, 'https://haninox.com/media/upload/sanpham/xe-day-3-tang-inox-304-4.jpg'),
            (32, 'https://royalmed.com.vn/wp-content/uploads/2022/12/XDT3T-3-4-1200x1200.jpg'),
            (33, 'https://image.made-in-china.com/2f0j00BpEvkVsaaHcz/Medical-ABS-Hospital-Trolley-Nursing-Crash-Cart-Medical-Trolley-Hospital-Emergency-Equipment-List.jpg'),
            (33, 'https://image.made-in-china.com/2f0j00ZWpcilyFlEqs/ABS-Hospital-Medical-Emergency-Crash-Trolley.jpg'),
            (33, 'https://5.imimg.com/data5/SELLER/Default/2025/7/530099739/ZZ/WB/EG/147544443/abs-emergency-crash-cart-trolley-1000x1000.png'),
            (34, 'https://www.medicare.co.za/wp-content/uploads/2020/11/Light-model-KS-Q3.jpg'),
            (34, 'https://img.waimaoniu.net/2077/2077-202401051438561468.jpg'),
            (34, 'https://m.media-amazon.com/images/I/41FgxsXQHBL.jpg'),
            (35, 'https://yiacomedshop.com/wp-content/uploads/2025/01/medium_1k2a1093.jpg'),
            (35, 'https://image.made-in-china.com/2f0j00mTKcdjtBpwok/Medical-Equipment-Ultra-Slim-LED-X-Ray-Film-Viewer-Side-Lit-with-Triple-Panel-Wall-Mounted-or-Bracket.jpg'),
            (35, 'https://cdnb.medi-shop.gr/44637-large_default/slim-x-ray-film-viewer-double-led-0804492.jpg'),
            (36, 'https://www.beurer.co.za/cdn/shop/files/BM28ONPACK65830EDITSEP25-1_700x700.jpg?v=1778231135'),
            (36, 'https://www.eurocarewellness.co.za/cdn/shop/products/BM_28_application___use_image_6830e990-a23b-44f4-9e40-ead44c9a37d9.jpg?v=1692187293&width=1000'),
            (36, 'https://www.chemistwarehouse.com.au/_next/image?url=https:%2F%2Fstatic.chemistwarehouse.com.au%2Fams%2Fmedia%2Fpi%2F143061%2FMP-2-800.jpg&w=1080&q=75'),
            (44, 'https://medaval.ie/images/devices/BoSo/BS-90.jpg'),
            (44, 'https://www.mistrymedical.com/image/cache/catalog/Boso/Boso-Bs90-55-08-200-800x600.jpg'),
            (44, 'https://www.medical-world.co.uk/images/thumbs/001/0010375_sphyg-self-test-boso-bs90_415.jpeg'),
            (56, 'https://kworthotics.com/cdn/shop/products/MTBMaternityBelt.jpg?v=1588371325&width=533'),
            (56, 'https://alfahealthcaresupplyinc.com/wp-content/uploads/2024/05/81j8rpG-N-L._SL1500_.jpg'),
            (62, 'https://cdn.chiaki.vn/unsafe/0x960/left/top/smart/filters:quality(75)/https://chiaki.vn/upload/product/2024/05/dai-lung-ho-tro-cot-song-lumbar-art-cor3200-6650047038249-24052024100728.jpg'),
            (62, 'https://cdn.chiaki.vn/unsafe/0x960/left/top/smart/filters:quality(75)/https://chiaki.vn/upload/product/2024/05/dai-lung-ho-tro-cot-song-lumbar-art-cor3200-6650046d15a0a-24052024100725.jpg'),
            (62, 'https://cdn.chiaki.vn/unsafe/0x640/left/top/smart/filters:quality(70)/https://chiaki.vn/upload/news/content/2024/05/dai-lung-ho-tro-cot-song-lumbar-art-cor3200-1-jfif-1716520024-24052024100704.jfif'),
            (63, 'http://peskyhernia.com/cdn/shop/files/orione-lumbosacral-support-in-highly-breathable-fabric-air-dry-ref-3084.jpg?v=1712747061'),
            (63, 'https://peskyhernia.com/cdn/shop/files/orione-v-shaped-lumbosacral-support-ref-3082.jpg?v=1712747080&width=533')
          ) v(ProductId, Url)
          JOIN @Trong t ON t.ProductId = v.ProductId;",
    };

    public static void EnsureUpToDate(AppDbContext db, ILogger logger)
    {
        foreach (var sql in Scripts)
        {
            try
            {
                db.Database.ExecuteSqlRaw(sql);
            }
            catch (Exception ex)
            {
                // Không chặn API khởi động, chỉ ghi log để biết máy nào DB đang lệch
                logger.LogError(ex, "Không cập nhật được schema DB: {Sql}", sql);
            }
        }
    }
}
