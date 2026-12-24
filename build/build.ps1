<#
.SYNOPSIS
  Build YFaster, đóng gói bundle autoloader và (tùy chọn) cài vào máy.

.EXAMPLE
  ./build/build.ps1                 # build + test + tạo dist/YFaster.bundle và dist/YFaster.bundle.zip
  ./build/build.ps1 -Install        # như trên + cài cho người dùng hiện tại (%APPDATA%)
  ./build/build.ps1 -Install -AllUsers   # cài cho mọi người dùng (%PROGRAMDATA%, cần chạy PowerShell quyền Admin)
  ./build/build.ps1 -Uninstall      # gỡ bundle
  ./build/build.ps1 -RequireCivil3D R24,R25   # bắt buộc có YFaster.Civil3D.dll cho R24 và R25, thiếu thì báo lỗi (dùng cho CI self-hosted)

.PARAMETER RequireCivil3D
  Danh sách series (R24, R25, R26) bắt buộc phải build được YFaster.Civil3D.dll.
  Chấp nhận mảng (-RequireCivil3D R24,R25) hoặc một chuỗi ("R24,R25" / "R24 R25").

.NOTES
  Đóng AutoCAD/Civil 3D trước khi -Install hoặc -Uninstall (DLL đang chạy sẽ bị khóa).
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')] [string] $Configuration = 'Release',
    [switch] $Install,
    [switch] $Uninstall,
    [switch] $AllUsers,
    [switch] $SkipTests,
    [string[]] $RequireCivil3D = @()
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$bundle = Join-Path $dist 'YFaster.bundle'
$pluginsRoot = if ($AllUsers) { Join-Path $env:ProgramFiles 'Autodesk\ApplicationPlugins' } else { Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins' }
$installed = Join-Path $pluginsRoot 'YFaster.bundle'

# Chuẩn hóa -RequireCivil3D: tách theo dấu phẩy/khoảng trắng, viết hoa, kiểm tra hợp lệ
$validSeries = @('R24', 'R25', 'R26')
$required = @($RequireCivil3D | ForEach-Object { $_ -split '[,;\s]+' } | Where-Object { $_ } | ForEach-Object { $_.Trim().ToUpperInvariant() } | Select-Object -Unique)
foreach ($s in $required) {
    if ($validSeries -notcontains $s) { throw "-RequireCivil3D: series '$s' không hợp lệ (chỉ nhận $($validSeries -join ', '))." }
}

function Assert-AutoCADClosed {
    $running = Get-Process -Name 'acad' -ErrorAction SilentlyContinue
    if ($running) { throw 'AutoCAD/Civil 3D đang chạy. Hãy đóng lại rồi chạy lại lệnh.' }
}

if ($Uninstall) {
    Assert-AutoCADClosed
    if (Test-Path $installed) { Remove-Item $installed -Recurse -Force; Write-Host "Đã gỡ: $installed" -ForegroundColor Green }
    else { Write-Host "Không thấy bundle tại $installed" }
    return
}

# 1) Test lõi nghiệp vụ
if (-not $SkipTests) {
    dotnet test (Join-Path $root 'tests/YFaster.Core.Tests') -c $Configuration --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Unit test thất bại.' }
}

# 2) Build toàn bộ solution (3 target: net48 / net8.0-windows / net10.0-windows)
# Xóa đầu ra cũ của YFaster.Civil3D để -RequireCivil3D không đạt sai nhờ DLL còn sót từ lần build trước
# (khi lần này thiếu AeccDbMgd.dll thì project build rỗng và không ghi đè DLL cũ).
foreach ($stale in @("src/YFaster.Civil3D/bin/$Configuration", "src/YFaster.Civil3D/obj/$Configuration")) {
    $stalePath = Join-Path $root $stale
    if (Test-Path $stalePath) { Remove-Item $stalePath -Recurse -Force }
}
dotnet build (Join-Path $root 'YFaster.sln') -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build thất bại.' }

# 3) Đóng gói bundle
if (Test-Path $bundle) { Remove-Item $bundle -Recurse -Force }
New-Item -ItemType Directory -Path $bundle | Out-Null
Copy-Item (Join-Path $root 'bundle/PackageContents.xml') $bundle
Copy-Item (Join-Path $root 'LICENSE') $bundle

# File cấu hình ngưỡng tiêu chuẩn (H5) -> Contents/Resources/standards.vi.json
$resources = Join-Path $bundle 'Contents/Resources'
New-Item -ItemType Directory -Path $resources -Force | Out-Null
$standards = Join-Path $root 'config/standards.vi.json'
if (Test-Path $standards) {
    Copy-Item $standards (Join-Path $resources 'standards.vi.json')
} else {
    Write-Host "Chưa có $standards - bundle không kèm file ngưỡng tiêu chuẩn." -ForegroundColor Yellow
}

$map = [ordered]@{ 'R24' = 'net48'; 'R25' = 'net8.0-windows'; 'R26' = 'net10.0-windows' }
$civilStatus = [ordered]@{}
foreach ($series in $map.Keys) {
    $tfm = $map[$series]
    $target = Join-Path $bundle "Contents/Windows/$series"
    New-Item -ItemType Directory -Path $target -Force | Out-Null

    $acadOut = Join-Path $root "src/YFaster.AutoCAD/bin/$Configuration/$tfm"
    Copy-Item (Join-Path $acadOut 'YFaster.*') $target   # dll, pdb, runtimeconfig.json

    $c3dDll = Join-Path $root "src/YFaster.Civil3D/bin/$Configuration/$tfm/YFaster.Civil3D.dll"
    if (Test-Path $c3dDll) {
        Copy-Item $c3dDll $target
        $civilStatus[$series] = $true
        Write-Host "[$series] Có nhóm lệnh Civil 3D" -ForegroundColor Green
    } else {
        $civilStatus[$series] = $false
        Write-Host "[$series] Không có DLL Civil 3D (thiếu AeccDbMgd/AecBaseMgd lúc build) - chỉ lệnh AutoCAD" -ForegroundColor Yellow
    }
}

# Tóm tắt: series -> có/không nhóm lệnh Civil 3D
Write-Host ''
Write-Host 'Tóm tắt bundle:' -ForegroundColor Cyan
foreach ($series in $civilStatus.Keys) {
    $has = $civilStatus[$series]
    $mark = if ($required -contains $series) { ' (bắt buộc)' } else { '' }
    $text = if ($has) { 'có Civil 3D' } else { 'KHÔNG có Civil 3D' }
    Write-Host ("  {0}: {1}{2}" -f $series, $text, $mark) -ForegroundColor $(if ($has) { 'Green' } elseif ($mark) { 'Red' } else { 'Yellow' })
}
$missing = @($required | Where-Object { -not $civilStatus[$_] })
if ($missing.Count -gt 0) {
    throw "Thiếu YFaster.Civil3D.dll cho: $($missing -join ', ') (yêu cầu bởi -RequireCivil3D). Kiểm tra cảnh báo 'Không tìm thấy AeccDbMgd.dll' trong log build, biến môi trường YT_C3D_DIR_<series> hoặc lib/Civil3D/<series>."
}

# Script cài đặt đi kèm (artifact CI = YFaster.bundle/ + install.ps1 + install.cmd + kiem-tra.cmd)
Copy-Item (Join-Path $PSScriptRoot 'install.ps1') $dist -Force
Copy-Item (Join-Path $PSScriptRoot 'install.cmd') $dist -Force
Copy-Item (Join-Path $PSScriptRoot 'kiem-tra.cmd') $dist -Force

$zip = Join-Path $dist 'YFaster.bundle.zip'
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $bundle -DestinationPath $zip
Write-Host "Bundle: $bundle" -ForegroundColor Cyan
Write-Host "Zip:    $zip" -ForegroundColor Cyan

# 4) Cài đặt
if ($Install) {
    Assert-AutoCADClosed
    New-Item -ItemType Directory -Path $pluginsRoot -Force | Out-Null
    if (Test-Path $installed) { Remove-Item $installed -Recurse -Force }
    Copy-Item $bundle $installed -Recurse
    Write-Host "Đã cài vào: $installed. Mở AutoCAD/Civil 3D, Ribbon có tab 'YT CAD' (Civil 3D có thêm tab 'YT Civil 3D')." -ForegroundColor Green
}
