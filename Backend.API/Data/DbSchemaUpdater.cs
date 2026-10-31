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
