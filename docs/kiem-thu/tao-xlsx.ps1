# Tạo file .xlsx đơn giản từ mảng dòng (không cần Excel): chuỗi lưu inlineStr, số lưu dạng số
function TaoXlsx([string]$file, $dong) {
  Add-Type -A System.IO.Compression; Add-Type -A System.IO.Compression.FileSystem
  if (Test-Path $file) { Remove-Item $file }
  $rows = New-Object Text.StringBuilder; $r = 0
  foreach ($d in $dong) { $r++; [void]$rows.Append("<row r=`"$r`">"); $c = 0
    foreach ($o in $d) { $c++; $ten = [char](64 + $c) + "$r"
      if ($null -eq $o -or $o -eq '') { continue }
      if ($o -is [int] -or $o -is [decimal] -or $o -is [double]) { [void]$rows.Append("<c r=`"$ten`"><v>$o</v></c>") }
      else { [void]$rows.Append("<c r=`"$ten`" t=`"inlineStr`"><is><t>$([Security.SecurityElement]::Escape([string]$o))</t></is></c>") } }
    [void]$rows.Append('</row>') }
  $z = [IO.Compression.ZipFile]::Open($file, 'Create')
  function Them($ten, $noi) { $e = $z.CreateEntry($ten); $w = New-Object IO.StreamWriter($e.Open(), (New-Object Text.UTF8Encoding($false))); $w.Write($noi); $w.Close() }
  Them '[Content_Types].xml' '<?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>'
  Them '_rels/.rels' '<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>'
  Them 'xl/workbook.xml' '<?xml version="1.0" encoding="UTF-8"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="TonKho" sheetId="1" r:id="rId1"/></sheets></workbook>'
  Them 'xl/_rels/workbook.xml.rels' '<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>'
  Them 'xl/worksheets/sheet1.xml' ('<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>' + $rows.ToString() + '</sheetData></worksheet>')
  $z.Dispose()
}
