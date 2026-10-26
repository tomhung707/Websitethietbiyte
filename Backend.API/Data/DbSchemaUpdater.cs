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
