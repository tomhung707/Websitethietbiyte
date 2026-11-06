# Đo thời gian phản hồi API gợi ý (Bảng 5.x trong báo cáo): mỗi API chạy 5 lần khởi động rồi đo 100 lần, đo từ phía client.
param([string]$Api = 'http://localhost:7020', [string]$KetQua = (Join-Path $PSScriptRoot 'thoi-gian-phan-hoi.json'))
Add-Type -AssemblyName System.Net.Http
$http = New-Object System.Net.Http.HttpClient
function DangNhap($email) {
  $c = New-Object System.Net.Http.StringContent ((@{ Email = $email; MatKhau = '123456' } | ConvertTo-Json)), ([Text.Encoding]::UTF8), 'application/json'
  ($http.PostAsync("$Api/api/auth/login", $c).Result.Content.ReadAsStringAsync().Result | ConvertFrom-Json).token
}
function DoThoiGian($ten, $url, $token, $soHanhVi) {
  $ds = New-Object System.Collections.Generic.List[double]
  for ($i = 0; $i -lt 105; $i++) {
    $req = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::Get), "$Api/$url"
    if ($token) { $req.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue 'Bearer', $token }
    $sw = [Diagnostics.Stopwatch]::StartNew(); $res = $http.SendAsync($req).Result; [void]$res.Content.ReadAsStringAsync().Result; $sw.Stop()
    if (-not $res.IsSuccessStatusCode) { throw "$url trả mã $([int]$res.StatusCode)" }
    if ($i -ge 5) { $ds.Add($sw.Elapsed.TotalMilliseconds) }
  }
  $s = $ds | Sort-Object
  [pscustomobject]@{ Api = $ten; SoHanhVi = $soHanhVi; TrungBinh = [Math]::Round(($s | Measure-Object -Average).Average, 1); TrungVi = [Math]::Round(($s[49] + $s[50]) / 2, 1); P95 = [Math]::Round($s[94], 1); LonNhat = [Math]::Round($s[99], 1) }
}
$it = DangNhap 'khachhang1@gmail.com'; $nhieu = DangNhap 'tomhungkhach1@gmail.com'
$kq = @(
  DoThoiGian 'Gợi ý trang chủ, K = 6' 'api/recommendation/top-k?k=6' $it 'khachhang1'
  DoThoiGian 'Gợi ý trang chủ, K = 6' 'api/recommendation/top-k?k=6' $nhieu 'tomhungkhach1'
  DoThoiGian 'Gợi ý trang chủ, K = 10' 'api/recommendation/top-k?k=10' $it 'khachhang1'
  DoThoiGian 'Gợi ý trang chi tiết, K = 4' 'api/products/recommendations?productId=1&k=4' $it 'khachhang1'
  DoThoiGian 'Đối chứng: danh sách 12 sản phẩm' 'api/products?page=1&pageSize=12&ghiNhan=false' $null ''
)
$kq | Format-Table -AutoSize
$kq | ConvertTo-Json | Set-Content -Path $KetQua -Encoding UTF8
