<#
.SYNOPSIS
  Cài (hoặc gỡ) YFaster Tools vào AutoCAD/Civil 3D bằng cơ chế Autoloader.

.DESCRIPTION
  Chép thư mục YFaster.bundle vào %APPDATA%\Autodesk\ApplicationPlugins\YFaster.bundle
  (hoặc %PROGRAMDATA%\... với -AllUsers). Autoloader CHỈ nạp thư mục có đuôi ".bundle",
  nên script luôn đặt đúng tên YFaster.bundle dù thư mục nguồn tên gì.
  Script cũng gỡ dấu "tải từ Internet" (Unblock-File) để AutoCAD 2024 (.NET Framework 4.8) nạp được DLL.

.EXAMPLE
  install.cmd                                   # bấm đúp: cài cho người dùng hiện tại
  powershell -ExecutionPolicy Bypass -File install.ps1
  powershell -ExecutionPolicy Bypass -File install.ps1 -AllUsers     # cần quyền Admin
  powershell -ExecutionPolicy Bypass -File install.ps1 -Uninstall
  powershell -ExecutionPolicy Bypass -File install.ps1 -Source "D:\tai ve\YFaster.bundle"
#>
[CmdletBinding()]
param(
    # Thư mục bundle nguồn (chứa PackageContents.xml). Bỏ trống: tự tìm cạnh script.
    [string] $Source,
    [switch] $AllUsers,
    [switch] $Uninstall
)

$ErrorActionPreference = 'Stop'
$pluginsRoot = if ($AllUsers) { Join-Path $env:ProgramData 'Autodesk\ApplicationPlugins' } else { Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins' }
$target = Join-Path $pluginsRoot 'YFaster.bundle'

function Assert-AutoCADClosed {
    if (Get-Process -Name 'acad' -ErrorAction SilentlyContinue) {
        throw 'AutoCAD/Civil 3D đang chạy (DLL đang bị khóa). Hãy đóng hết rồi chạy lại.'
    }
}

function Find-BundleSource([string] $start) {
    # Ưu tiên YFaster.bundle cạnh script, sau đó mọi thư mục con có PackageContents.xml của YFaster.
    $direct = Join-Path $start 'YFaster.bundle'
    if (Test-Path (Join-Path $direct 'PackageContents.xml')) { return $direct }
    if (Test-Path (Join-Path $start 'PackageContents.xml')) { return $start }
    $hit = Get-ChildItem -Path $start -Filter 'PackageContents.xml' -Recurse -Depth 2 -ErrorAction SilentlyContinue |
        Where-Object { (Get-Content $_.FullName -Raw) -match 'Name="YFaster Tools"' } |
        Select-Object -First 1
    if ($hit) { return $hit.DirectoryName }
    return $null
}

if ($Uninstall) {
    Assert-AutoCADClosed
    if (Test-Path $target) {
        Remove-Item $target -Recurse -Force
        Write-Host "Đã gỡ: $target" -ForegroundColor Green
    } else {
        Write-Host "Không thấy bản cài tại $target"
    }
    return
}

if (-not $Source) { $Source = Find-BundleSource $PSScriptRoot }
if (-not $Source -or -not (Test-Path (Join-Path $Source 'PackageContents.xml'))) {
    throw "Không tìm thấy thư mục bundle (có PackageContents.xml) cạnh script. Giải nén đủ file tải về, hoặc chỉ rõ bằng -Source."
}
$Source = (Resolve-Path $Source).Path

$manifest = [xml](Get-Content (Join-Path $Source 'PackageContents.xml') -Raw -Encoding UTF8)
$version = $manifest.ApplicationPackage.AppVersion

Assert-AutoCADClosed
New-Item -ItemType Directory -Path $pluginsRoot -Force | Out-Null
if (Test-Path $target) { Remove-Item $target -Recurse -Force }
Copy-Item $Source $target -Recurse
Get-ChildItem $target -Recurse -File | Unblock-File

# Báo nhóm lệnh Civil 3D có trong bản cài theo từng dòng phiên bản
Write-Host "Đã cài YFaster Tools $version vào: $target" -ForegroundColor Green
foreach ($s in 'R24', 'R25', 'R26') {
    $dir = Join-Path $target "Contents\Windows\$s"
    if (-not (Test-Path (Join-Path $dir 'YFaster.AutoCAD.dll'))) { continue }
    $c3d = Test-Path (Join-Path $dir 'YFaster.Civil3D.dll')
    $label = @{ R24 = 'AutoCAD/Civil 3D 2024'; R25 = '2025-2026'; R26 = '2027' }[$s]
    Write-Host ("  {0} ({1}): {2}" -f $s, $label, $(if ($c3d) { 'có nhóm lệnh Civil 3D' } else { 'chỉ lệnh AutoCAD' }))
}
Write-Host "Mở AutoCAD/Civil 3D: Ribbon có tab 'YT CAD' (và 'YT Civil 3D'). Không thấy thì gõ YT_RIBBON."
