# Kịch bản kiểm thử chức năng qua API (Bảng 6.5 trong báo cáo).
# Chạy trên CSDL KIỂM THỬ (bản sao tạo từ Database/CreateDatabase.sql), không chạy trên CSDL đang dùng:
# kịch bản tạo đơn, huỷ đơn, sửa tồn kho và bắn nhiều đơn cùng lúc.
#
# Cách chạy (PowerShell, tại thư mục gốc repo):
#   1. Tạo CSDL kiểm thử: thay tên WebsiteTrangThietBiYTe -> WebsiteTrangThietBiYTe_KiemThu trong CreateDatabase.sql rồi chạy bằng sqlcmd/SSMS
#   2. Chạy Backend.API trỏ vào CSDL đó, ví dụ:
#        $env:ConnectionStrings__DefaultConnection = 'Server=.\SQLEXPRESS;Database=WebsiteTrangThietBiYTe_KiemThu;Trusted_Connection=True;TrustServerCertificate=True;'
#        dotnet run --project Backend.API --urls http://localhost:7020
#   3. .\docs\kiem-thu\kiem-thu-api.ps1 -Api http://localhost:7020
#   TC28 (giới hạn lượt hỏi trợ lý) cần một Backend.API khác có đặt Claude__ApiKey (key giả cũng được):
#        .\docs\kiem-thu\kiem-thu-api.ps1 -Api http://localhost:7020 -ApiCoKey http://localhost:7021
param(
  [string]$Api = 'http://localhost:7020',
  [string]$ApiCoKey = '',
  [string]$KetNoi = 'Server=.\SQLEXPRESS;Database=WebsiteTrangThietBiYTe_KiemThu;Trusted_Connection=True;TrustServerCertificate=True;',
  [string]$KetQua = (Join-Path $PSScriptRoot 'ket-qua-kiem-thu.md')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$http = New-Object System.Net.Http.HttpClient; $http.Timeout = [TimeSpan]::FromSeconds(120)
$dsKetQua = New-Object System.Collections.Generic.List[object]

# ---------- Tiện ích ----------
function Goi([string]$method, [string]$url, $body = $null, [string]$token = '') {
  $req = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::new($method)), $url
  if ($token) { $req.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue 'Bearer', $token }
  if ($null -ne $body) { $req.Content = New-Object System.Net.Http.StringContent (ConvertTo-Json $body -Depth 6 -Compress), ([Text.Encoding]::UTF8), 'application/json' }
  $res = $http.SendAsync($req).Result
  $text = $res.Content.ReadAsStringAsync().Result
  $json = $null; try { if ($text) { $json = $text | ConvertFrom-Json } } catch { }
  [pscustomobject]@{ Code = [int]$res.StatusCode; Text = $text; Json = $json }
}
function ThongBao($r) {
  if ($null -eq $r.Json) { return '' }
  if ($r.Json -is [string]) { return $r.Json }
  if ($r.Json.PSObject.Properties['message']) { return [string]$r.Json.message }
  if ($r.Json.PSObject.Properties['errors']) { return (($r.Json.errors.PSObject.Properties | ForEach-Object { $_.Value }) | Select-Object -First 1) }
  ''
}
function Sql([string]$cau) {
  $cn = New-Object System.Data.SqlClient.SqlConnection $KetNoi; $cn.Open()
  try { $cmd = $cn.CreateCommand(); $cmd.CommandText = $cau; $da = New-Object System.Data.SqlClient.SqlDataAdapter $cmd; $t = New-Object System.Data.DataTable; [void]$da.Fill($t); ,$t } finally { $cn.Close() }
}
function GhiKetQua([string]$ma, [string]$truongHop, [string]$mongDoi, [string]$thucTe, [bool]$dat) {
  $dsKetQua.Add([pscustomobject]@{ Ma = $ma; TruongHop = $truongHop; MongDoi = $mongDoi; ThucTe = $thucTe; DanhGia = $(if ($dat) { 'Đạt' } else { 'Không đạt' }) })
  $mau = 'Red'; if ($dat) { $mau = 'Green' }
  Write-Host ("{0,-5} {1,-9} {2}" -f $ma, $(if ($dat) { 'Đạt' } else { 'KHÔNG ĐẠT' }), $thucTe) -ForegroundColor $mau
}
function DangNhap([string]$email) {
  $r = Goi 'POST' "$Api/api/auth/login" @{ Email = $email; MatKhau = '123456' }
  if ($r.Code -ne 200) { throw "Không đăng nhập được $email (mã $($r.Code)): $($r.Text)" }
  $r.Json
}

# ---------- Chuẩn bị dữ liệu ----------
$khach = DangNhap 'khachhang1@gmail.com'; $kho = DangNhap 'khonv1@medequip.vn'; $cskh = DangNhap 'cskh1@medequip.vn'; $admin = DangNhap 'admin1@medequip.vn'
$tinh = (Goi 'GET' "$Api/api/diachi/tinh").Json
$tinhA = $tinh[0].tinhId; $tinhB = $tinh[1].tinhId
$pxA = (Goi 'GET' "$Api/api/diachi/phuong-xa/$tinhA").Json[0].phuongXaId
$pxB = (Goi 'GET' "$Api/api/diachi/phuong-xa/$tinhB").Json[0].phuongXaId
$diaChi = @{ SoNhaTenDuongGiao = '12 Đường Kiểm Thử'; TinhId = $tinhA; PhuongXaId = $pxA; SDTNhan = '0912345678'; XacNhanChinhChu = $true; PhuongThucThanhToan = 'COD'; PhuongThucGiaoHang = 'GiaoHangTieuChuan'; ChiNhanhId = 1 }
function DonHang($chiTiet, $ghiDe = @{}) { $d = $diaChi.Clone(); foreach ($k in $ghiDe.Keys) { $d[$k] = $ghiDe[$k] }; $d.ChiTiet = @($chiTiet); $d }
# Sản phẩm đang bán, còn hạn, có tồn ở chi nhánh 1
$sp = Sql "SELECT TOP 12 p.ProductId, p.TenSP, p.Gia, i.SoLuongTon FROM Products p JOIN Inventory i ON i.ProductId = p.ProductId AND i.ChiNhanhId = 1
           WHERE p.TrangThai = 1 AND (p.HanSuDung IS NULL OR p.HanSuDung >= CAST(GETDATE() AS date)) AND i.SoLuongTon >= 2 ORDER BY p.ProductId"
$p1 = $sp.Rows[0]
function TonKho([int]$maSP) { [int](Sql "SELECT SoLuongTon FROM Inventory WHERE ProductId = $maSP AND ChiNhanhId = 1").Rows[0][0] }
Write-Host "API: $Api | Sản phẩm thử: #$($p1.ProductId) $($p1.TenSP), tồn $($p1.SoLuongTon)" -ForegroundColor Cyan

# ---------- TC01 - TC07: tài khoản, gợi ý ----------
$r = Goi 'POST' "$Api/api/auth/login" @{ Email = 'khachhang1@gmail.com'; MatKhau = 'sai-mat-khau' }
GhiKetQua 'TC01' 'Đăng nhập sai mật khẩu' 'Từ chối, mã 401' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 401)
GhiKetQua 'TC02' 'Đăng nhập đúng' 'Trả token, vai trò KhachHang' "Mã 200, vai trò $($khach.roleName)" ($khach.roleName -eq 'KhachHang' -and $khach.token)
$r = Goi 'POST' "$Api/api/auth/send-otp" @{ Email = 'khachhang1@gmail.com' }
GhiKetQua 'TC03' 'Gửi OTP cho email đã tồn tại' 'Báo email đã được sử dụng' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)
$r = Goi 'POST' "$Api/api/auth/register" @{ HoTen = 'Kiểm Thử'; Email = "kiemthu$([DateTime]::Now.Ticks)@example.com"; MatKhau = 'MatKhau@123'; SDT = '0912345678'; TinhId = $tinhA; PhuongXaId = $pxA; SoNhaTenDuong = '1 Đường A'; Otp = '000000' }
GhiKetQua 'TC04' 'Đăng ký với OTP sai' 'Báo OTP không hợp lệ' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)
$r = Goi 'GET' "$Api/api/recommendation/top-k?k=6"
GhiKetQua 'TC05' 'Gọi API gợi ý khi chưa đăng nhập' 'Từ chối, mã 401' "Mã $($r.Code)" ($r.Code -eq 401)
$r = Goi 'GET' "$Api/api/recommendation/top-k?k=6" $null $khach.token
$ids = @($r.Json | ForEach-Object { $_.productId }); $khac = @($ids | Select-Object -Unique).Count
GhiKetQua 'TC06' 'Gợi ý Top-K cho khách có lịch sử' 'Trả đúng 6 sản phẩm, không trùng' "Mã $($r.Code), $($ids.Count) sản phẩm, $khac sản phẩm khác nhau" ($r.Code -eq 200 -and $ids.Count -eq 6 -and $khac -eq 6)
$r = Goi 'GET' "$Api/api/products/recommendations?productId=$($p1.ProductId)&k=4"
$ids = @($r.Json | ForEach-Object { $_.productId })
$dmP1 = [int](Sql "SELECT CategoryId FROM Products WHERE ProductId = $($p1.ProductId)").Rows[0][0]
$cungDm = if ($ids.Count) { [int](Sql "SELECT COUNT(*) FROM Products WHERE CategoryId = $dmP1 AND ProductId IN ($($ids -join ','))").Rows[0][0] } else { 0 }
GhiKetQua 'TC07' 'Gợi ý ở trang chi tiết cho khách vãng lai' 'Trả 4 sản phẩm liên quan tới sản phẩm đang xem (quan tâm cùng hoặc cùng danh mục), không chứa chính nó' "Mã $($r.Code), $($ids.Count) sản phẩm, $cungDm sản phẩm cùng danh mục, $(if ($ids -contains $p1.ProductId) { 'có' } else { 'không chứa' }) sản phẩm $($p1.ProductId)" ($r.Code -eq 200 -and $ids.Count -eq 4 -and $cungDm -ge 1 -and -not ($ids -contains $p1.ProductId))

# ---------- TC08 - TC13: đặt hàng, tồn kho, huỷ ----------
$mot = @{ ProductId = [int]$p1.ProductId; SoLuong = 1 }
$r = Goi 'POST' "$Api/api/orders" (DonHang $mot @{ XacNhanChinhChu = $false }) $khach.token
GhiKetQua 'TC08' 'Đặt hàng chưa xác nhận chính chủ' 'Từ chối đặt hàng' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)
$r = Goi 'POST' "$Api/api/orders" (DonHang $mot @{ PhuongXaId = $pxB }) $khach.token
GhiKetQua 'TC09' 'Đặt hàng sai địa giới' 'Báo lỗi địa chỉ' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)
$ton = TonKho $p1.ProductId
$r = Goi 'POST' "$Api/api/orders" (DonHang @{ ProductId = [int]$p1.ProductId; SoLuong = $ton + 1 }) $khach.token
GhiKetQua 'TC10' 'Đặt vượt số lượng tồn' 'Báo không đủ hàng, nêu số còn lại' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400 -and (ThongBao $r) -match "Còn lại: $ton")
$truoc = TonKho $p1.ProductId
$r = Goi 'POST' "$Api/api/orders" (DonHang $mot) $khach.token
$sau = TonKho $p1.ProductId; $don = $r.Json
$dungTien = $don -and ([decimal]$don.tongTien -eq [decimal]$p1.Gia + 30000)
GhiKetQua 'TC11' 'Đặt hàng hợp lệ' 'Tạo đơn Chờ xác nhận, tồn giảm 1, cộng phí 30.000 đ' "Mã $($r.Code), đơn #$($don.orderId) $($don.trangThai), tồn $truoc → $sau, tổng $($don.tongTien) (giá $([decimal]$p1.Gia) + 30000)" ($r.Code -eq 201 -and $don.trangThai -eq 'ChoXacNhan' -and $sau -eq $truoc - 1 -and $dungTien)
$r = Goi 'POST' "$Api/api/orders/$($don.orderId)/cancel" $null $khach.token
$hoan = TonKho $p1.ProductId; $tt = (Sql "SELECT TrangThai FROM Orders WHERE OrderId = $($don.orderId)").Rows[0][0]
GhiKetQua 'TC12' 'Khách huỷ đơn chờ xác nhận' 'Đơn Đã huỷ, tồn kho được hoàn' "Mã $($r.Code), trạng thái $tt, tồn $sau → $hoan" ($r.Code -eq 200 -and $tt -eq 'DaHuy' -and $hoan -eq $truoc)
$r = Goi 'PUT' "$Api/api/orders/$($don.orderId)/trangthai" @{ TrangThai = 'DaXacNhan' } $cskh.token
GhiKetQua 'TC13' 'Mở lại đơn đã huỷ' 'Từ chối' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)

# ---------- TC14 - TC21: đánh giá, phân quyền, danh mục, tài khoản, Dashboard, hỗ trợ ----------
$chuaMua = (Sql "SELECT TOP 1 p.ProductId FROM Products p WHERE p.TrangThai = 1 AND NOT EXISTS (SELECT 1 FROM OrderDetails d JOIN Orders o ON o.OrderId = d.OrderId
                 WHERE d.ProductId = p.ProductId AND o.UserId = $($khach.userId) AND o.TrangThai = 'DaGiao') ORDER BY p.ProductId").Rows[0][0]
$r = Goi 'POST' "$Api/api/reviews" @{ ProductId = [int]$chuaMua; SoSao = 5; NoiDung = 'Kiểm thử' } $khach.token
GhiKetQua 'TC14' 'Đánh giá sản phẩm chưa mua' 'Từ chối' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)
$r = Goi 'PUT' "$Api/api/inventory/$($p1.ProductId)" @{ SoLuongTon = 5; SoLuongToiThieu = 5; ChiNhanhId = 1 } $khach.token
GhiKetQua 'TC15' 'Khách gọi API cập nhật tồn kho' 'Từ chối, mã 403' "Mã $($r.Code)" ($r.Code -eq 403)
$r = Goi 'PUT' "$Api/api/inventory/$($p1.ProductId)" @{ SoLuongTon = -1; SoLuongToiThieu = 5; ChiNhanhId = 1 } $kho.token
GhiKetQua 'TC16' 'Cập nhật tồn kho số âm' 'Báo lỗi' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)
$cha = (Sql "SELECT TOP 1 c.CategoryId FROM Categories c WHERE EXISTS (SELECT 1 FROM Categories x WHERE x.DanhMucChaId = c.CategoryId) ORDER BY c.CategoryId").Rows[0][0]
$r = Goi 'DELETE' "$Api/api/categories/$cha" $null $kho.token
GhiKetQua 'TC17' 'Xoá danh mục còn danh mục con' 'Từ chối, nêu lý do' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)
$r = Goi 'PUT' "$Api/api/users/$($admin.userId)/toggle-status" $null $cskh.token
GhiKetQua 'TC18' 'Khoá tài khoản quản trị viên' 'Từ chối' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 403)
$r = Goi 'GET' "$Api/api/dashboard/tong-quan?timeRange=all" $null $admin.token
GhiKetQua 'TC19' 'Dashboard toàn thời gian' 'Trả KPI, chỉ số gợi ý' "Mã $($r.Code), recommendedSales = $($r.Json.recommendedSales), totalBehaviors = $($r.Json.totalBehaviors)" ($r.Code -eq 200 -and $null -ne $r.Json.totalBehaviors)
$r = Goi 'POST' "$Api/api/support/tickets" @{ ChuDe = ''; NoiDung = '' } $khach.token
GhiKetQua 'TC20' 'Gửi phiếu hỗ trợ thiếu nội dung' 'Báo lỗi nhập liệu' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)
$r = Goi 'POST' "$Api/api/support/tickets" @{ ChuDe = 'Kiểm thử phiếu'; LoaiVanDe = 'SanPham'; NoiDung = 'Nội dung kiểm thử' } $khach.token
$phieu = Goi 'GET' "$Api/api/support/tickets/$($r.Json.ticketId)" $null $khach.token
$ttPhieu = $phieu.Json.phieu.trangThai
GhiKetQua 'TC21' 'Gửi phiếu hỗ trợ hợp lệ' 'Tạo phiếu trạng thái Mới' "Mã $($r.Code), phiếu #$($r.Json.ticketId), trạng thái $ttPhieu" ($r.Code -eq 200 -and $ttPhieu -eq 'Moi')

# ---------- TC22: đặt hàng đồng thời khi kho còn 1 ----------
$soVong = 10; $soYeuCau = 10; $tongThanhCong = 0; $chiTietVong = @(); $tonCuoi = @()
for ($v = 0; $v -lt $soVong; $v++) {
  $p = $sp.Rows[$v + 1]; $maSP = [int]$p.ProductId
  [void](Sql "UPDATE Inventory SET SoLuongTon = 1 WHERE ProductId = $maSP AND ChiNhanhId = 1; SELECT 1")
  $json = ConvertTo-Json (DonHang @{ ProductId = $maSP; SoLuong = 1 }) -Depth 6 -Compress
  $tasks = for ($i = 0; $i -lt $soYeuCau; $i++) {
    $req = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::Post), "$Api/api/orders"
    $req.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue 'Bearer', $khach.token
    $req.Content = New-Object System.Net.Http.StringContent $json, ([Text.Encoding]::UTF8), 'application/json'
    $http.SendAsync($req)
  }
  [System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]$tasks)
  $ok = @($tasks | Where-Object { [int]$_.Result.StatusCode -eq 201 }).Count
  $tongThanhCong += $ok; $chiTietVong += $ok; $tonCuoi += (TonKho $maSP)
}
$datTC22 = ($tongThanhCong -eq $soVong) -and (@($tonCuoi | Where-Object { $_ -ne 0 }).Count -eq 0)
GhiKetQua 'TC22' 'Đặt hàng đồng thời khi kho còn 1' 'Chỉ 1 đơn thành công, tồn kho bằng 0' "$soVong vòng, mỗi vòng $soYeuCau yêu cầu gửi cùng lúc: số đơn thành công mỗi vòng [$($chiTietVong -join ', ')], tổng $tongThanhCong đơn cho $soVong sản phẩm; tồn cuối [$($tonCuoi -join ', ')]" $datTC22

# ---------- TC23, TC28: trợ lý tư vấn AI ----------
$cauHoi = @{ messages = @(@{ role = 'user'; content = 'Kiểm thử trợ lý' }) }
$r = Goi 'POST' "$Api/api/chat" $cauHoi
GhiKetQua 'TC23' 'Hỏi trợ lý khi chưa cấu hình khoá API' 'Từ chối, mã 503, đề nghị gọi hotline' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 503)
if ($ApiCoKey) {
  $ma = @(); for ($i = 1; $i -le 31; $i++) { $ma += (Goi 'POST' "$ApiCoKey/api/chat" $cauHoi).Code }
  $r = Goi 'POST' "$ApiCoKey/api/chat" $cauHoi
  $truoc30 = @($ma[0..29] | Where-Object { $_ -eq 429 }).Count
  GhiKetQua 'TC28' 'Gửi câu hỏi thứ 31 trong 10 phút từ cùng một máy' 'Từ chối, mã 429' "30 câu đầu không bị chặn ($truoc30 lần 429), câu thứ 31: mã $($ma[30]): $(ThongBao $r)" ($truoc30 -eq 0 -and $ma[30] -eq 429)
}

# ---------- TC29 - TC35: chi nhánh, nhập tồn kho bằng Excel ----------
. (Join-Path $PSScriptRoot 'tao-xlsx.ps1')
$thuMucTam = Join-Path $env:TEMP 'kiem_thu_excel'; New-Item -ItemType Directory -Force $thuMucTam | Out-Null
$tieuDe = @('Mã SP', 'Tên sản phẩm', 'Danh mục', 'Nhà cung cấp', 'Giá', 'Số lượng', 'Mức tối thiểu')
function GuiFile([int]$chiNhanh, [string]$file, [string]$cheDo, [bool]$xemTruoc, [string]$token) {
  $nd = New-Object System.Net.Http.MultipartFormDataContent
  $tep = New-Object System.Net.Http.ByteArrayContent (, [IO.File]::ReadAllBytes($file))
  $nd.Add($tep, 'file', [IO.Path]::GetFileName($file))
  $nd.Add((New-Object System.Net.Http.StringContent $cheDo), 'cheDo')
  $nd.Add((New-Object System.Net.Http.StringContent ($xemTruoc.ToString().ToLower())), 'xemTruoc')
  $req = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::Post), "$Api/api/ChiNhanh/$chiNhanh/nhap-excel"
  $req.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue 'Bearer', $token
  $req.Content = $nd
  $res = $http.SendAsync($req).Result; $text = $res.Content.ReadAsStringAsync().Result
  $json = $null; try { if ($text) { $json = $text | ConvertFrom-Json } } catch { }
  [pscustomobject]@{ Code = [int]$res.StatusCode; Text = $text; Json = $json }
}
$req = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::Get), "$Api/api/ChiNhanh/mau-excel?chiNhanhId=1"
$req.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue 'Bearer', $kho.token
$res = $http.SendAsync($req).Result; $byte = $res.Content.ReadAsByteArrayAsync().Result
GhiKetQua 'TC29' 'Tải file Excel mẫu của chi nhánh' 'Trả file .xlsx' "Mã $([int]$res.StatusCode), $($byte.Length) byte" ([int]$res.StatusCode -eq 200 -and $byte[0] -eq 0x50 -and $byte[1] -eq 0x4B)

$tepCsv = Join-Path $thuMucTam 'ton-kho.csv'; 'Mã SP,Số lượng' | Set-Content $tepCsv
$r = GuiFile 1 $tepCsv 'DatLai' $true $kho.token
GhiKetQua 'TC30' 'Nhập file không phải .xlsx' 'Từ chối, nêu định dạng hỗ trợ' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)

$spX = Sql "SELECT TOP 1 p.ProductId, p.MaSP FROM Products p JOIN Inventory i ON i.ProductId = p.ProductId AND i.ChiNhanhId = 1 WHERE p.MaSP IS NOT NULL AND p.TrangThai = 1 ORDER BY p.ProductId DESC"
$maX = [string]$spX.Rows[0].MaSP; $idX = [int]$spX.Rows[0].ProductId
$tepHopLe = Join-Path $thuMucTam 'hop-le.xlsx'; TaoXlsx $tepHopLe @($tieuDe, @($maX, '', '', '', '', [int]7, [int]5))
$tonTruoc = TonKho $idX; $lsTruoc = [int](Sql "SELECT COUNT(*) FROM LichSuNhapKho WHERE ChiNhanhId = 1").Rows[0][0]
$r = GuiFile 1 $tepHopLe 'CongThem' $true $kho.token; $tonSau = TonKho $idX
GhiKetQua 'TC31' 'Kiểm tra file ở bước xem trước' 'Trả kết quả từng dòng, tồn kho không đổi' "Mã $($r.Code), $($r.Json.soCapNhat) dòng cập nhật, chưa lưu, tồn $tonTruoc → $tonSau" ($r.Code -eq 200 -and -not $r.Json.daLuu -and $r.Json.soCapNhat -eq 1 -and $tonSau -eq $tonTruoc)

$tepLoi = Join-Path $thuMucTam 'co-loi.xlsx'; TaoXlsx $tepLoi @($tieuDe, @($maX, '', '', '', '', [int]9, [int]5), @('', 'Sản phẩm thiếu giá', '', '', '', [int]3, ''))
$r = GuiFile 1 $tepLoi 'CongThem' $false $kho.token; $tonSau = TonKho $idX
GhiKetQua 'TC32' 'Xác nhận nhập file còn dòng lỗi' 'Không ghi dòng nào, báo lỗi theo dòng' "Mã $($r.Code), $($r.Json.soLoi) dòng lỗi, chưa lưu, tồn $tonTruoc → $tonSau" ($r.Code -eq 200 -and -not $r.Json.daLuu -and $r.Json.soLoi -ge 1 -and $tonSau -eq $tonTruoc)

$r = GuiFile 1 $tepHopLe 'CongThem' $false $kho.token; $tonSau = TonKho $idX; $lsSau = [int](Sql "SELECT COUNT(*) FROM LichSuNhapKho WHERE ChiNhanhId = 1").Rows[0][0]
GhiKetQua 'TC33' 'Xác nhận nhập file hợp lệ, chế độ cộng thêm' 'Tồn kho tăng đúng, ghi lịch sử nhập' "Mã $($r.Code), đã lưu, tồn $tonTruoc → $tonSau, số lần nhập $lsTruoc → $lsSau" ($r.Code -eq 200 -and $r.Json.daLuu -and $tonSau -eq $tonTruoc + 7 -and $lsSau -eq $lsTruoc + 1)

$tenCN = "Chi nhánh kiểm thử $([DateTime]::Now.Ticks)"
$r = Goi 'POST' "$Api/api/ChiNhanh" @{ TenChiNhanh = $tenCN; DiaChi = '1 Đường Kiểm Thử'; SDT = '0912345678' } $admin.token; $idCN = [int]$r.Json.chiNhanhId
$hienTruoc = @((Goi 'GET' "$Api/api/ChiNhanh/cong-khai").Json | ForEach-Object { $_ } | ForEach-Object { $_.chiNhanhId }) -contains $idCN
$r = GuiFile $idCN $tepHopLe 'DatLai' $false $admin.token
$ttCN = (Sql "SELECT TrangThai FROM ChiNhanh WHERE ChiNhanhId = $idCN").Rows[0][0]; $hienSau = @((Goi 'GET' "$Api/api/ChiNhanh/cong-khai").Json | ForEach-Object { $_ } | ForEach-Object { $_.chiNhanhId }) -contains $idCN
GhiKetQua 'TC34' 'Chi nhánh mới nhập kho lần đầu' 'Trước khi nhập khách chưa thấy; sau khi nhập chuyển Hoạt động' "Trước khi nhập: khách $(if ($hienTruoc) { 'thấy' } else { 'không thấy' }); sau khi nhập: trạng thái $ttCN, khách $(if ($hienSau) { 'thấy' } else { 'không thấy' })" (-not $hienTruoc -and $ttCN -eq 'HoatDong' -and $hienSau)
[void](Goi 'PUT' "$Api/api/ChiNhanh/$idCN/trang-thai" @{ TrangThai = 'TamNgung' } $admin.token)

[void](Goi 'PUT' "$Api/api/users/$($kho.userId)/chi-nhanh" @{ ChiNhanhId = $idCN } $admin.token)
$r = GuiFile 1 $tepHopLe 'CongThem' $true $kho.token
GhiKetQua 'TC35' 'Nhân viên kho nhập cho chi nhánh không được gán' 'Từ chối, mã 403' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 403)
[void](Goi 'PUT' "$Api/api/users/$($kho.userId)/chi-nhanh" @{ ChiNhanhId = $null } $admin.token)

# ---------- TC36 - TC38: ưu đãi và hoá đơn GTGT ----------
$km = Sql "SELECT TOP 1 pm.PromotionId, pm.PhanTramGiam, pp.ProductId, p.Gia FROM Promotions pm JOIN ProductPromotions pp ON pp.PromotionId = pm.PromotionId JOIN Products p ON p.ProductId = pp.ProductId JOIN Inventory i ON i.ProductId = p.ProductId AND i.ChiNhanhId = 1
           WHERE pm.TrangThai = 1 AND pm.NgayBatDau <= GETDATE() AND pm.NgayKetThuc >= GETDATE() AND p.TrangThai = 1 AND i.SoLuongTon >= 1 ORDER BY pm.PromotionId"
$kmR = $km.Rows[0]; $giam = [Math]::Round([decimal]$kmR.Gia * [decimal]$kmR.PhanTramGiam / 100, 0, [MidpointRounding]::AwayFromZero)
$r = Goi 'POST' "$Api/api/orders" (DonHang @{ ProductId = [int]$kmR.ProductId; SoLuong = 1 } @{ PromotionId = [int]$kmR.PromotionId }) $khach.token; $donKM = $r.Json
GhiKetQua 'TC36' 'Đặt hàng có chọn ưu đãi' 'Máy chủ tự tính số tiền giảm, tổng tiền đúng' "Mã $($r.Code), giá $([decimal]$kmR.Gia), giảm $($kmR.PhanTramGiam)% = $($donKM.soTienGiam), tổng $($donKM.tongTien)" ($r.Code -eq 201 -and [decimal]$donKM.soTienGiam -eq $giam -and [decimal]$donKM.tongTien -eq [decimal]$kmR.Gia - $giam + 30000)

$r = Goi 'POST' "$Api/api/orders" (DonHang $mot @{ XuatHoaDon = $true; LoaiNguoiMuaHD = 'DoanhNghiep'; TenNguoiMuaHD = 'Công ty Kiểm Thử'; DiaChiHD = '1 Đường A'; MaSoThueHD = '123' }) $khach.token
GhiKetQua 'TC37' 'Yêu cầu hoá đơn với mã số thuế sai' 'Từ chối, không tạo đơn' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)

foreach ($tt in 'DaXacNhan', 'DangGiao', 'DaGiao') { $rTT = Goi 'PUT' "$Api/api/orders/$($donKM.orderId)/trangthai" @{ TrangThai = $tt } $cskh.token }
$r = Goi 'GET' "$Api/api/orders/$($donKM.orderId)/hoa-don" $null $khach.token
GhiKetQua 'TC38' 'Lập hoá đơn khi đơn chuyển sang Đã giao' 'Cấp ký hiệu, số hoá đơn; tổng hoá đơn bằng tổng đơn' "Mã $($r.Code), hoá đơn $($r.Json.kyHieuHoaDon)-$($r.Json.soHoaDon), tiền chưa thuế $($r.Json.tongChuaThue) + thuế $($r.Json.tongThue) = $($r.Json.tongThanhToan)" ($r.Code -eq 200 -and $r.Json.soHoaDon -gt 0 -and [decimal]$r.Json.tongChuaThue + [decimal]$r.Json.tongThue -eq [decimal]$donKM.tongTien -and [decimal]$r.Json.tongThanhToan -eq [decimal]$donKM.tongTien)

# ---------- TC39 - TC41: thông báo trạng thái đơn hàng ----------
function SoChuaDoc([string]$token) { [int](Goi 'GET' "$Api/api/notifications/unread-count" $null $token).Json.soChuaDoc }
$truocTB = SoChuaDoc $khach.token
$r = Goi 'POST' "$Api/api/orders" (DonHang $mot) $khach.token; $donTB = $r.Json
$rTT = Goi 'PUT' "$Api/api/orders/$($donTB.orderId)/trangthai" @{ TrangThai = 'DaXacNhan' } $cskh.token
$sauTB = SoChuaDoc $khach.token
$moiNhat = @((Goi 'GET' "$Api/api/notifications?limit=1" $null $khach.token).Json)[0]
GhiKetQua 'TC39' 'Nhân viên xác nhận đơn hàng' 'Khách có thêm thông báo chưa đọc về đúng đơn' "Đặt đơn #$($donTB.orderId) rồi xác nhận (mã $($rTT.Code)): chưa đọc $truocTB → $sauTB, mới nhất: $($moiNhat.tieuDe)" ($rTT.Code -eq 200 -and $sauTB -eq $truocTB + 2 -and $moiNhat.orderId -eq $donTB.orderId -and $moiNhat.tieuDe -like '*xác nhận*')

$r = Goi 'PUT' "$Api/api/notifications/$($moiNhat.notificationId)/read" $null $khach.token
$sauDoc = SoChuaDoc $khach.token
GhiKetQua 'TC40' 'Khách mở một thông báo' 'Thông báo chuyển sang đã đọc, số chưa đọc giảm 1' "Mã $($r.Code), chưa đọc $sauTB → $sauDoc" ($r.Code -eq 200 -and $sauDoc -eq $sauTB - 1)

$r = Goi 'PUT' "$Api/api/notifications/$($moiNhat.notificationId)/read" $null $cskh.token
GhiKetQua 'TC41' 'Tài khoản khác đánh dấu thông báo của khách' 'Không tìm thấy, mã 404' "Mã $($r.Code)" ($r.Code -eq 404)
[void](Goi 'POST' "$Api/api/orders/$($donTB.orderId)/cancel" $null $khach.token)

# ---------- TC42: khoá lạc quan khi hai nhân viên cùng sửa một sản phẩm ----------
$goc = (Goi 'GET' "$Api/api/products/$($p1.ProductId)").Json
function BanSua($p, [string]$ten) { @{ MaSP = $p.maSP; TenSP = $ten; MoTa = $p.moTa; ThongSoKyThuat = $p.thongSoKyThuat; HuongDanSuDung = $p.huongDanSuDung; HanSuDung = $p.hanSuDung; BaoHanhThang = $p.baoHanhThang; Gia = $p.gia; HinhAnh = $p.hinhAnh; CategoryId = $p.categoryId; SupplierId = $p.supplierId; TrangThai = $p.trangThai; RowVersion = $p.rowVersion } }
$r1 = Goi 'PUT' "$Api/api/products/$($p1.ProductId)" (BanSua $goc "$($goc.tenSP) (A)") $kho.token
$r2 = Goi 'PUT' "$Api/api/products/$($p1.ProductId)" (BanSua $goc "$($goc.tenSP) (B)") $admin.token
$tenSau = (Goi 'GET' "$Api/api/products/$($p1.ProductId)").Json.tenSP
GhiKetQua 'TC42' 'Hai nhân viên cùng mở form và lần lượt lưu một sản phẩm' 'Người lưu trước thành công; người lưu sau bị từ chối mã 409, không ghi đè' "Lần 1 mã $($r1.Code); lần 2 mã $($r2.Code): $(ThongBao $r2); tên hiện tại: $tenSau" ($r1.Code -eq 200 -and $r2.Code -eq 409 -and $tenSau -like '*(A)')
$moi = (Goi 'GET' "$Api/api/products/$($p1.ProductId)").Json
[void](Goi 'PUT' "$Api/api/products/$($p1.ProductId)" (BanSua $moi $goc.tenSP) $admin.token)

# ---------- TC43 - TC47: quản trị viên thêm, sửa, xoá tài khoản ----------
$emailMoi = "nhanvien$([DateTime]::Now.Ticks)@medequip.vn"
$r = Goi 'POST' "$Api/api/users" @{ HoTen = 'Nhân Viên Kiểm Thử'; Email = $emailMoi; SDT = '0912345678'; MatKhau = '123456'; RoleName = 'NhanVienKho'; ChiNhanhId = 1 } $admin.token
$idMoi = [int]$r.Json.userId
$rLogin = Goi 'POST' "$Api/api/auth/login" @{ Email = $emailMoi; MatKhau = '123456' }
GhiKetQua 'TC43' 'Quản trị viên thêm tài khoản nhân viên kho' 'Tạo tài khoản, đăng nhập được với vai trò NhanVienKho' "Mã $($r.Code), tài khoản #$idMoi, đăng nhập mã $($rLogin.Code), vai trò $($rLogin.Json.roleName)" ($r.Code -eq 201 -and $rLogin.Code -eq 200 -and $rLogin.Json.roleName -eq 'NhanVienKho')

$r = Goi 'POST' "$Api/api/users" @{ HoTen = 'Trùng'; Email = $emailMoi; MatKhau = '123456'; RoleName = 'NhanVienKho' } $admin.token
GhiKetQua 'TC44' 'Thêm tài khoản trùng email' 'Từ chối, báo email đã được dùng' "Mã $($r.Code): $(ThongBao $r)" ($r.Code -eq 400)

$tk = (Goi 'GET' "$Api/api/users/$idMoi" $null $admin.token).Json
$r1 = Goi 'PUT' "$Api/api/users/$idMoi" @{ HoTen = 'Nhân Viên CSKH Kiểm Thử'; SDT = $tk.sdt; RoleName = 'NhanVienCSKH'; ChiNhanhId = $null; RowVersion = $tk.rowVersion } $admin.token
$r2 = Goi 'PUT' "$Api/api/users/$idMoi" @{ HoTen = 'Ghi đè'; SDT = $tk.sdt; RoleName = 'NhanVienKho'; ChiNhanhId = 1; RowVersion = $tk.rowVersion } $admin.token
$tkSau = (Goi 'GET' "$Api/api/users/$idMoi" $null $admin.token).Json
GhiKetQua 'TC45' 'Sửa vai trò tài khoản, rồi lưu lại từ form cũ' 'Lần 1 đổi được vai trò; lần 2 bị từ chối mã 409' "Lần 1 mã $($r1.Code), vai trò $($tkSau.roleName); lần 2 mã $($r2.Code): $(ThongBao $r2)" ($r1.Code -eq 200 -and $r2.Code -eq 409 -and $tkSau.roleName -eq 'NhanVienCSKH')

$r = Goi 'POST' "$Api/api/users" @{ HoTen = 'Thử'; Email = "cskh$([DateTime]::Now.Ticks)@medequip.vn"; MatKhau = '123456'; RoleName = 'NhanVienKho' } $cskh.token
GhiKetQua 'TC46' 'Nhân viên CSKH gọi API thêm tài khoản' 'Từ chối, mã 403' "Mã $($r.Code)" ($r.Code -eq 403)

$rCo = Goi 'DELETE' "$Api/api/users/$($khach.userId)" $null $admin.token
$rKhong = Goi 'DELETE' "$Api/api/users/$idMoi" $null $admin.token
$conTk = [int](Sql "SELECT COUNT(*) FROM Users WHERE UserId = $idMoi").Rows[0][0]
GhiKetQua 'TC47' 'Xoá tài khoản đã có đơn hàng và tài khoản chưa phát sinh giao dịch' 'Tài khoản có đơn bị từ chối; tài khoản mới bị xoá' "Có đơn: mã $($rCo.Code) ($(ThongBao $rCo)); chưa giao dịch: mã $($rKhong.Code), còn $conTk bản ghi" ($rCo.Code -eq 400 -and $rKhong.Code -eq 200 -and $conTk -eq 0)

# ---------- TC48: ghi hành vi thêm vào giỏ hàng ----------
$demGio = { [int](Sql "SELECT COUNT(*) FROM UserBehaviors WHERE UserId = $($khach.userId) AND ProductId = $($p1.ProductId) AND LoaiHanhVi = 'ThemGioHang' AND ThoiGian >= CAST(GETDATE() AS date)").Rows[0][0] }
$gioTruoc = & $demGio
$r1 = Goi 'POST' "$Api/api/products/$($p1.ProductId)/gio-hang" $null $khach.token
$r2 = Goi 'POST' "$Api/api/products/$($p1.ProductId)/gio-hang" $null $khach.token
$gioSau = & $demGio
GhiKetQua 'TC48' 'Khách thêm cùng một sản phẩm vào giỏ hai lần trong ngày' 'Ghi hành vi ThemGioHang trọng số 2, chỉ một lần mỗi ngày' "Mã $($r1.Code)/$($r2.Code), số bản ghi trong ngày $gioTruoc → $gioSau" ($r1.Code -eq 200 -and $r2.Code -eq 200 -and $gioSau -eq [Math]::Max(1, $gioTruoc))

# ---------- Ghi file kết quả ----------
$md = @("# Kết quả kiểm thử chức năng qua API", "", "Chạy lúc $(Get-Date -Format 'dd/MM/yyyy HH:mm') trên CSDL kiểm thử, API $Api.", "",
  "| Mã | Trường hợp | Kết quả mong đợi | Kết quả thực tế | Đánh giá |", "|---|---|---|---|---|")
foreach ($k in $dsKetQua) { $md += "| $($k.Ma) | $($k.TruongHop) | $($k.MongDoi) | $($k.ThucTe -replace '\|', '/') | $($k.DanhGia) |" }
$md | Set-Content -Path $KetQua -Encoding UTF8
$dat = @($dsKetQua | Where-Object { $_.DanhGia -eq 'Đạt' }).Count
Write-Host "`nĐạt $dat / $($dsKetQua.Count) ca. Kết quả lưu ở $KetQua" -ForegroundColor Cyan
$dsKetQua | ConvertTo-Json -Depth 3 | Set-Content -Path ([IO.Path]::ChangeExtension($KetQua, '.json')) -Encoding UTF8
