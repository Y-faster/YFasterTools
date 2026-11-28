<#
.SYNOPSIS
  Build YFaster, đóng gói bundle autoloader và (tùy chọn) cài vào máy.

.EXAMPLE
  ./build/build.ps1                 # build + test + tạo dist/YFaster.bundle và dist/YFaster.bundle.zip
  ./build/build.ps1 -Install        # như trên + cài cho người dùng hiện tại (%APPDATA%)
  ./build/build.ps1 -Install -AllUsers   # cài cho mọi người dùng (%PROGRAMDATA%, cần chạy PowerShell quyền Admin)
  ./build/build.ps1 -Uninstall      # gỡ bundle

.NOTES
  Đóng AutoCAD/Civil 3D trước khi -Install hoặc -Uninstall (DLL đang chạy sẽ bị khóa).
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')] [string] $Configuration = 'Release',
    [switch] $Install,
    [switch] $Uninstall,
    [switch] $AllUsers,
    [switch] $SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$bundle = Join-Path $dist 'YFaster.bundle'
$pluginsRoot = if ($AllUsers) { Join-Path $env:ProgramData 'Autodesk\ApplicationPlugins' } else { Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins' }
$installed = Join-Path $pluginsRoot 'YFaster.bundle'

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
dotnet build (Join-Path $root 'YFaster.sln') -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build thất bại.' }

# 3) Đóng gói bundle
if (Test-Path $bundle) { Remove-Item $bundle -Recurse -Force }
New-Item -ItemType Directory -Path $bundle | Out-Null
Copy-Item (Join-Path $root 'bundle/PackageContents.xml') $bundle
Copy-Item (Join-Path $root 'LICENSE') $bundle

$map = [ordered]@{ 'R24' = 'net48'; 'R25' = 'net8.0-windows'; 'R26' = 'net10.0-windows' }
foreach ($series in $map.Keys) {
    $tfm = $map[$series]
    $target = Join-Path $bundle "Contents/Windows/$series"
    New-Item -ItemType Directory -Path $target -Force | Out-Null

    $acadOut = Join-Path $root "src/YFaster.AutoCAD/bin/$Configuration/$tfm"
    Copy-Item (Join-Path $acadOut 'YFaster.*') $target   # dll, pdb, runtimeconfig.json

    $c3dDll = Join-Path $root "src/YFaster.Civil3D/bin/$Configuration/$tfm/YFaster.Civil3D.dll"
    if (Test-Path $c3dDll) {
        Copy-Item $c3dDll $target
        Write-Host "[$series] Có nhóm lệnh Civil 3D" -ForegroundColor Green
    } else {
        Write-Host "[$series] Không có DLL Civil 3D (thiếu AeccDbMgd/AecBaseMgd lúc build) - chỉ lệnh AutoCAD" -ForegroundColor Yellow
    }
}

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
    Write-Host "Đã cài vào: $installed. Mở AutoCAD/Civil 3D, tab 'YFaster' sẽ xuất hiện trên Ribbon." -ForegroundColor Green
}
