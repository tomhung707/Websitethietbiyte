# Vẽ các biểu đồ Chương 5 từ ket-qua-thuc-nghiem.json (PowerShell 5.1, System.Drawing)
param([string]$ThuMuc = $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
$j = Get-Content (Join-Path $ThuMuc 'ket-qua-thuc-nghiem.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$mau = @('#1f4e79', '#c0504d', '#9bbb59', '#8064a2', '#f79646', '#4bacc6', '#7f7f7f')
$fontTen = 'Times New Roman'
$vi = [Globalization.CultureInfo]::GetCultureInfo('vi-VN')
function So($x, $d = 2) { ([double]$x).ToString("N$d", $vi) }

function TaoNen($w, $h) {
  $bmp = New-Object Drawing.Bitmap $w, $h
  $bmp.SetResolution(200, 200)
  $g = [Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
  $g.Clear([Drawing.Color]::White)
  @($bmp, $g)
}
function Truc($g, $x0, $y0, $x1, $y1, $maxY, $buoc, $nhanY) {
  $f = New-Object Drawing.Font $fontTen, 9
  $but = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(210, 210, 210)), 1
  $den = New-Object Drawing.Pen ([Drawing.Color]::Black), 1.5
  for ($v = 0; $v -le $maxY + 1e-9; $v += $buoc) {
    $y = $y1 - ($v / $maxY) * ($y1 - $y0)
    $g.DrawLine($but, $x0, $y, $x1, $y)
    $t = So $v 1; $sz = $g.MeasureString($t, $f)
    $g.DrawString($t, $f, [Drawing.Brushes]::Black, $x0 - $sz.Width - 6, $y - $sz.Height / 2)
  }
  $g.DrawLine($den, $x0, $y1, $x1, $y1); $g.DrawLine($den, $x0, $y0, $x0, $y1)
  $fn = New-Object Drawing.Font $fontTen, 10
  $st = $g.Save(); $g.TranslateTransform(30, ($y0 + $y1) / 2); $g.RotateTransform(-90)
  $sz = $g.MeasureString($nhanY, $fn); $g.DrawString($nhanY, $fn, [Drawing.Brushes]::Black, - $sz.Width / 2, -12); $g.Restore($st)
}
function ChuThich($g, $ds, $x, $y, $dang = 'o') {
  $f = New-Object Drawing.Font $fontTen, 9
  for ($i = 0; $i -lt $ds.Count; $i++) {
    $br = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($mau[$i]))
    $g.FillRectangle($br, $x, $y + $i * 30 + 6, 26, 14)
    $g.DrawString($ds[$i], $f, [Drawing.Brushes]::Black, $x + 34, $y + $i * 30)
  }
}

# ---- Hình 1: HR@6 của các phương án trên ba kịch bản (cột nhóm) ----
$pa = @('Ngẫu nhiên', 'Bán chạy', 'Phiên bản bản thảo ban đầu', 'Content-Based (0,90/0,0625/0,0375)', 'Item-Based CF thuần', 'Kết hợp (cài đặt hiện tại)')
$nhanPa = @('Ngẫu nhiên', 'Bán chạy', 'Bản thảo ban đầu', 'Content-Based', 'Item-Based CF thuần', 'Kết hợp (hiện tại)')
$kb = @('ChonDeu', 'UuTienPhoBien', 'MuaKem'); $nhanKb = @('Kịch bản 1: chọn đều', 'Kịch bản 2: ưu tiên phổ biến', 'Kịch bản 3: mua kèm')
$r = TaoNen 2400 1250; $bmp = $r[0]; $g = $r[1]
$x0 = 140; $x1 = 1850; $y0 = 60; $y1 = 1080
Truc $g $x0 $y0 $x1 $y1 0.8 0.1 'HR@6'
$nhom = ($x1 - $x0) / $kb.Count; $rong = ($nhom - 120) / $pa.Count
$fs = New-Object Drawing.Font $fontTen, 7; $fk = New-Object Drawing.Font $fontTen, 10
for ($k = 0; $k -lt $kb.Count; $k++) {
  for ($p = 0; $p -lt $pa.Count; $p++) {
    $v = [double]$j.soSanh.($kb[$k]).($pa[$p]).'HR@6'
    $x = $x0 + $k * $nhom + 60 + $p * $rong; $h = $v / 0.8 * ($y1 - $y0)
    $br = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($mau[$p]))
    $g.FillRectangle($br, [float]$x, [float]($y1 - $h), [float]($rong - 8), [float]$h)
    $t = So $v 3; $sz = $g.MeasureString($t, $fs)
    $g.DrawString($t, $fs, [Drawing.Brushes]::Black, [float]($x + ($rong - 8 - $sz.Width) / 2), [float]($y1 - $h - $sz.Height))
  }
  $sz = $g.MeasureString($nhanKb[$k], $fk)
  $g.DrawString($nhanKb[$k], $fk, [Drawing.Brushes]::Black, [float]($x0 + $k * $nhom + ($nhom - $sz.Width) / 2), [float]($y1 + 20))
}
ChuThich $g $nhanPa 1890 80
$bmp.Save((Join-Path $ThuMuc 'hinh-so-sanh-hr6.png'), [Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose()

# Hàm vẽ biểu đồ đường
function BieuDoDuong($tep, $nhanX, $dsDuong, $tenDuong, $maxY, $buoc, $nhanTrucX, $nhanTrucY) {
  $r = TaoNen 2400 1250; $bmp = $r[0]; $g = $r[1]
  $x0 = 140; $x1 = 1850; $y0 = 60; $y1 = 1060
  Truc $g $x0 $y0 $x1 $y1 $maxY $buoc $nhanTrucY
  $n = $nhanX.Count; $kc = ($x1 - $x0 - 120) / ($n - 1)
  $f = New-Object Drawing.Font $fontTen, 9
  for ($i = 0; $i -lt $n; $i++) {
    $x = $x0 + 60 + $i * $kc; $sz = $g.MeasureString($nhanX[$i], $f)
    $g.DrawString($nhanX[$i], $f, [Drawing.Brushes]::Black, [float]($x - $sz.Width / 2), [float]($y1 + 12))
  }
  $fn = New-Object Drawing.Font $fontTen, 10; $sz = $g.MeasureString($nhanTrucX, $fn)
  $g.DrawString($nhanTrucX, $fn, [Drawing.Brushes]::Black, [float](($x0 + $x1 - $sz.Width) / 2), [float]($y1 + 70))
  for ($d = 0; $d -lt $dsDuong.Count; $d++) {
    $c = [Drawing.ColorTranslator]::FromHtml($mau[$d]); $pen = New-Object Drawing.Pen $c, 5
    if ($d % 2 -eq 1) { $pen.DashStyle = 'Dash' }
    $br = New-Object Drawing.SolidBrush $c
    $pts = for ($i = 0; $i -lt $n; $i++) { New-Object Drawing.PointF ([float]($x0 + 60 + $i * $kc)), ([float]($y1 - [double]$dsDuong[$d][$i] / $maxY * ($y1 - $y0))) }
    $g.DrawLines($pen, [Drawing.PointF[]]$pts)
    foreach ($p in $pts) { $g.FillEllipse($br, $p.X - 9, $p.Y - 9, 18, 18) }
  }
  ChuThich $g $tenDuong 1890 80
  $bmp.Save((Join-Path $ThuMuc $tep), [Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose()
}

# ---- Hình 2: HR@6 theo trọng số CF ----
$beta = $j.doNhayCF | ForEach-Object { So $_.trongSoCF 1 }
BieuDoDuong 'hinh-do-nhay-cf.png' $beta @(
  ($j.doNhayCF | ForEach-Object { $_.ChonDeu_HR6 }), ($j.doNhayCF | ForEach-Object { $_.UuTienPhoBien_HR6 }), ($j.doNhayCF | ForEach-Object { $_.MuaKem_HR6 })
) @('Kịch bản 1', 'Kịch bản 2', 'Kịch bản 3') 0.8 0.1 'Trọng số CF β (trọng số danh mục = 0,9 − β)' 'HR@6'

# ---- Hình 3: theo thời gian bán rã ----
$h = $j.doNhayBanRa | ForEach-Object { if ($_.banRaNgay -match '^\d') { "$($_.banRaNgay) ngày" } else { 'Không suy giảm' } }
BieuDoDuong 'hinh-ban-ra.png' $h @(
  ($j.doNhayBanRa | ForEach-Object { $_.UuTienPhoBien_HR6 }), ($j.doNhayBanRa | ForEach-Object { $_.UuTienPhoBien_NDCG6 }),
  ($j.doNhayBanRa | ForEach-Object { $_.MuaKem_HR6 }), ($j.doNhayBanRa | ForEach-Object { $_.MuaKem_NDCG6 })
) @('KB2 HR@6', 'KB2 NDCG@6', 'KB3 HR@6', 'KB3 NDCG@6') 0.8 0.1 'Thời gian bán rã H' 'Giá trị chỉ số'

# ---- Hình 4: khách có ít hành vi ----
$m = $j.khachMoi | ForEach-Object { if ($_.soHanhVi -eq 'Toàn bộ') { 'Toàn bộ' } else { "$($_.soHanhVi)" } }
$cot = @('Bán chạy', 'Content-Based (0,90/0,0625/0,0375)', 'Item-Based CF thuần', 'Kết hợp (cài đặt hiện tại)')
BieuDoDuong 'hinh-khach-moi.png' $m @($cot | ForEach-Object { $c = $_; ,@($j.khachMoi | ForEach-Object { $_.$c }) }) @('Bán chạy', 'Content-Based', 'Item-Based CF thuần', 'Kết hợp (hiện tại)') 0.5 0.1 'Số hành vi gần nhất được giữ lại của mỗi khách (kịch bản 3)' 'HR@6'
'Đã vẽ xong'
