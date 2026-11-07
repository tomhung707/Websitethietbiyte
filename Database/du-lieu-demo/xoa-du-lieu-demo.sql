-- =====================================================================
-- Xoá toàn bộ dữ liệu do sinh-du-lieu-demo.sql tạo (khách có email đuôi @khachdemo.vn và mọi dữ liệu của họ).
-- Đơn chưa xong (ChoXacNhan, DaXacNhan, DangGiao) đang giữ hàng nên được cộng trả lại tồn kho trước khi xoá.
-- Cách chạy:  sqlcmd -S .\SQLEXPRESS -d WebsiteTrangThietBiYTe -I -f 65001 -i Database\du-lieu-demo\xoa-du-lieu-demo.sql
-- =====================================================================
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRAN;

DECLARE @demo TABLE (UserId int PRIMARY KEY);
INSERT @demo SELECT UserId FROM Users WHERE Email LIKE N'%@khachdemo.vn';

DECLARE @don TABLE (OrderId int PRIMARY KEY);
INSERT @don SELECT o.OrderId FROM Orders o JOIN @demo d ON d.UserId = o.UserId;

UPDATE iv SET SoLuongTon = iv.SoLuongTon + x.sl, NgayCapNhat = GETDATE()
FROM Inventory iv
JOIN (SELECT od.ProductId, o.ChiNhanhId, SUM(od.SoLuong) sl
      FROM Orders o JOIN @don d ON d.OrderId = o.OrderId JOIN OrderDetails od ON od.OrderId = o.OrderId
      WHERE o.TrangThai IN (N'ChoXacNhan', N'DaXacNhan', N'DangGiao')
      GROUP BY od.ProductId, o.ChiNhanhId) x ON x.ProductId = iv.ProductId AND x.ChiNhanhId = iv.ChiNhanhId;

DELETE wm FROM WarrantyMedias wm JOIN WarrantyRequests w ON w.RequestId = wm.RequestId JOIN @demo d ON d.UserId = w.UserId;
DELETE w FROM WarrantyRequests w JOIN @demo d ON d.UserId = w.UserId;
DELETE r FROM Reviews r JOIN @demo d ON d.UserId = r.UserId;
DELETE b FROM UserBehaviors b JOIN @demo d ON d.UserId = b.UserId;
DELETE l FROM RecommendationLogs l JOIN @demo d ON d.UserId = l.UserId;
DELETE n FROM Notifications n JOIN @demo d ON d.UserId = n.UserId;
DELETE a FROM UserAddresses a JOIN @demo d ON d.UserId = a.UserId;
DELETE m FROM SupportMessages m JOIN SupportTickets t ON t.TicketId = m.TicketId JOIN @demo d ON d.UserId = t.UserId;
DELETE t FROM SupportTickets t JOIN @demo d ON d.UserId = t.UserId;
DELETE m FROM SupportMessages m JOIN @demo d ON d.UserId = m.NguoiGuiId;
DELETE c FROM CustomerNotes c JOIN @demo d ON d.UserId = c.UserId;
DELETE c FROM CareActivities c JOIN @demo d ON d.UserId = c.UserId;
DELETE od FROM OrderDetails od JOIN @don d ON d.OrderId = od.OrderId;
DELETE o FROM Orders o JOIN @don d ON d.OrderId = o.OrderId;
DELETE u FROM Users u JOIN @demo d ON d.UserId = u.UserId;

COMMIT;
SELECT N'Đã xoá khách demo' muc, (SELECT COUNT(*) FROM @demo) so UNION ALL SELECT N'Đã xoá đơn demo', (SELECT COUNT(*) FROM @don);
