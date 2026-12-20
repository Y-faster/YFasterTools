<#
.SYNOPSIS
  Cài, gỡ hoặc kiểm tra YFaster Tools cho AutoCAD/Civil 3D (cơ chế Autoloader .bundle).

.DESCRIPTION
  Mặc định cài vào %ProgramFiles%\Autodesk\ApplicationPlugins\YFaster.bundle (mọi người dùng trên máy, cần quyền Admin).
    Lỗi 20/12/2026: AutoCAD/Civil 3D 2026 (R25.1) KHÔNG còn nạp bundle trong %ProgramData%\Autodesk\ApplicationPlugins
    (Autodesk bỏ vị trí này vì mọi người dùng ghi được, xem blog.autodesk.io "Enhancing Security by Removing ProgramData
    Support for AutoCAD Plugins"): APPAUTOLOADER List không thấy YFaster, không báo lỗi. Vị trí được hỗ trợ: %ProgramFiles%
    (mọi người dùng) và %APPDATA% (một người dùng). Program Files được tin cậy sẵn và dùng được cho 2024–2027.
    Lỗi 16/12/2026: %APPDATA% không được tin cậy sẵn (SECURELOAD) nên -CurrentUser phải ghi thêm TRUSTEDPATHS.
  Nếu không có quyền ghi vào Program Files, script tự hỏi quyền Admin (UAC) rồi chạy lại.
  Script cũng: thêm thư mục bundle vào TRUSTEDPATHS của mọi hồ sơ AutoCAD của người dùng (bảo hiểm khi SECURELOAD = 2),
  gỡ dấu "tải từ Internet" (Unblock-File, cần cho AutoCAD 2024 .NET Framework 4.8), xóa bản cài cũ ở vị trí khác để
  không nạp trùng, liệt kê các bản AutoCAD/Civil 3D trên máy và cảnh báo bản nào bundle này không hỗ trợ đủ.
  Mọi thông báo được ghi vào %LOCALAPPDATA%\YFaster\install.log để gửi lại khi cần hỗ trợ.

.EXAMPLE
  install.cmd                     # bấm đúp: cài vào Program Files (tự hỏi quyền Admin)
  install.cmd -CurrentUser        # chỉ người dùng hiện tại (%APPDATA%) + TRUSTEDPATHS, không cần Admin
  install.cmd -Check              # chỉ kiểm tra, không thay đổi gì (= kiem-tra.cmd)
  install.cmd -Uninstall          # gỡ ở mọi vị trí và xóa khỏi TRUSTEDPATHS
  powershell -ExecutionPolicy Bypass -File install.ps1 -Source "D:\tai ve\YFaster.bundle"
#>
[CmdletBinding()]
param(
    # Thư mục bundle nguồn (chứa PackageContents.xml). Bỏ trống: tự tìm cạnh script.
    [string] $Source,
    [switch] $CurrentUser,
    # Giữ cho tương thích lệnh cũ: nay là mặc định (Program Files).
    [switch] $AllUsers,
    [switch] $Uninstall,
    [switch] $Check,
    # Nội bộ: đã chạy lại với quyền Admin, không hỏi UAC lần nữa.
    [switch] $Elevated
)

$ErrorActionPreference = 'Stop'
$bundleName = 'YFaster.bundle'
$userTarget = Join-Path $env:APPDATA "Autodesk\ApplicationPlugins\$bundleName"
$machineTarget = Join-Path $env:ProgramData "Autodesk\ApplicationPlugins\$bundleName"
$programFilesTarget = Join-Path $env:ProgramFiles "Autodesk\ApplicationPlugins\$bundleName"
$allTargets = @($programFilesTarget, $machineTarget, $userTarget)
$target = if ($CurrentUser) { $userTarget } else { $programFilesTarget }

# ---------- Nhật ký ----------
$logDir = Join-Path $env:LOCALAPPDATA 'YFaster'
$logFile = Join-Path $logDir 'install.log'
try { New-Item -ItemType Directory -Path $logDir -Force | Out-Null } catch { }
function Say([string] $text, [string] $color = '') {
    if ($color) { Write-Host $text -ForegroundColor $color } else { Write-Host $text }
    try { Add-Content -Path $logFile -Value $text -Encoding UTF8 } catch { }
}
try { if (-not $Elevated) { Set-Content -Path $logFile -Value ''; }; Add-Content -Path $logFile -Value ("=== YFaster install.ps1 " + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + " | máy " + $env:COMPUTERNAME + " | PowerShell " + $PSVersionTable.PSVersion) -Encoding UTF8 } catch { }

# ---------- Phiên bản AutoCAD ----------
# Dòng phiên bản -> thư mục trong bundle và tên năm
$seriesInfo = @{
    'R24.3' = @{ Dir = 'R24'; Year = '2024' }
    'R25.0' = @{ Dir = 'R25'; Year = '2025' }
    'R25.1' = @{ Dir = 'R25'; Year = '2026' }
    'R26.0' = @{ Dir = 'R26'; Year = '2027' }
}

function Get-AcadInstalls {
    # HKLM\SOFTWARE\Autodesk\AutoCAD\R25.1\ACAD-9101:409 ... (mỗi sản phẩm dựa trên AutoCAD một khóa ACAD-xxxx)
    $list = @()
    $root = 'HKLM:\SOFTWARE\Autodesk\AutoCAD'
    if (-not (Test-Path $root)) { return $list }
    foreach ($rel in Get-ChildItem $root -ErrorAction SilentlyContinue) {
        if ($rel.PSChildName -notmatch '^R\d+\.\d+$') { continue }
        foreach ($prod in Get-ChildItem $rel.PSPath -ErrorAction SilentlyContinue) {
            if ($prod.PSChildName -notmatch '^ACAD-') { continue }
            $p = Get-ItemProperty $prod.PSPath -ErrorAction SilentlyContinue
            $name = if ($p.ProductName) { $p.ProductName } else { 'AutoCAD ' + $rel.PSChildName }
            $loc = if ($p.AcadLocation) { $p.AcadLocation } elseif ($p.Location) { $p.Location } else { '' }
            if ($loc -and -not (Test-Path (Join-Path $loc 'acad.exe'))) { continue }   # khóa còn sót sau khi gỡ
            $list += [pscustomobject]@{ Series = $rel.PSChildName; Key = $prod.PSChildName; Name = $name; Location = $loc
                                        IsCivil = [bool]($loc -and (Test-Path (Join-Path $loc 'C3D\AeccDbMgd.dll'))) }
        }
    }
    return $list
}

function Get-ProfileVariableKeys {
    # HKCU\Software\Autodesk\AutoCAD\<Rxx.x>\<ACAD-xxxx>\Profiles\<hồ sơ>\Variables (chỉ có sau lần mở AutoCAD đầu tiên)
    $keys = @()
    $root = 'HKCU:\Software\Autodesk\AutoCAD'
    if (-not (Test-Path $root)) { return $keys }
    foreach ($rel in Get-ChildItem $root -ErrorAction SilentlyContinue) {
        if ($rel.PSChildName -notmatch '^R\d+\.\d+$') { continue }
        foreach ($prod in Get-ChildItem $rel.PSPath -ErrorAction SilentlyContinue) {
            $profiles = Join-Path $prod.PSPath 'Profiles'
            if (-not (Test-Path $profiles)) { continue }
            foreach ($pr in Get-ChildItem $profiles -ErrorAction SilentlyContinue) {
                $vars = Join-Path $pr.PSPath 'Variables'
                if (Test-Path $vars) {
                    $keys += [pscustomobject]@{ Series = $rel.PSChildName; Key = $prod.PSChildName; Profile = $pr.PSChildName; Path = $vars }
                }
            }
        }
    }
    return $keys
}

function Split-TrustedPaths([string] $value) {
    if (-not $value) { return @() }
    return @($value -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
}

function Test-SamePath([string] $a, [string] $b) {
    $na = ($a -replace '\\\.\.\.$', '').TrimEnd('\')
    $nb = ($b -replace '\\\.\.\.$', '').TrimEnd('\')
    return [string]::Equals($na, $nb, [StringComparison]::OrdinalIgnoreCase)
}

function Set-TrustedPath([string] $folder, [bool] $add) {
    # Thêm/xóa "<folder>\..." (dấu ... = tin cậy cả thư mục con) trong TRUSTEDPATHS của mọi hồ sơ.
    $entry = $folder.TrimEnd('\') + '\...'
    $count = 0
    foreach ($k in Get-ProfileVariableKeys) {
        $cur = (Get-ItemProperty -Path $k.Path -Name 'TRUSTEDPATHS' -ErrorAction SilentlyContinue).TRUSTEDPATHS
        $items = @(Split-TrustedPaths $cur)
        $has = @($items | Where-Object { Test-SamePath $_ $folder }).Count -gt 0
        if ($add -and -not $has) { $items += $entry }
        elseif (-not $add -and $has) { $items = @($items | Where-Object { -not (Test-SamePath $_ $folder) }) }
        else { continue }
        Set-ItemProperty -Path $k.Path -Name 'TRUSTEDPATHS' -Value ($items -join ';') -Type String
        $count++
    }
    return $count
}

function Test-IsAdmin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    return (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Assert-AutoCADClosed {
    if (Get-Process -Name 'acad' -ErrorAction SilentlyContinue) {
        throw 'AutoCAD/Civil 3D đang chạy (DLL bị khóa, TRUSTEDPATHS sẽ bị ghi đè khi thoát). Hãy đóng hết rồi chạy lại.'
    }
}

function Find-BundleSource([string] $start) {
    # Ưu tiên YFaster.bundle cạnh script, sau đó mọi thư mục con có PackageContents.xml của YFaster.
    $direct = Join-Path $start $bundleName
    if (Test-Path (Join-Path $direct 'PackageContents.xml')) { return $direct }
    if (Test-Path (Join-Path $start 'PackageContents.xml')) { return $start }
    $hit = Get-ChildItem -Path $start -Filter 'PackageContents.xml' -Recurse -Depth 2 -ErrorAction SilentlyContinue |
        Where-Object { (Get-Content $_.FullName -Raw) -match 'Name="YFaster Tools"' } |
        Select-Object -First 1
    if ($hit) { return $hit.DirectoryName }
    return $null
}

function Write-Report {
    # Báo cáo: bản AutoCAD đã cài, bundle đang ở đâu, có được tin cậy không, bản nào thiếu nhóm lệnh Civil 3D.
    Say ''
    Say '--- Kiểm tra máy ---' 'Cyan'
    $installs = @(Get-AcadInstalls)
    if ($installs.Count -eq 0) {
        Say 'Không tìm thấy AutoCAD/Civil 3D nào trong registry (HKLM\SOFTWARE\Autodesk\AutoCAD).' 'Yellow'
    }
    $bundles = @($allTargets | Where-Object { Test-Path (Join-Path $_ 'PackageContents.xml') })
    foreach ($b in $bundles) { Say "Bundle đang cài: $b" }
    if ($bundles.Count -eq 0) { Say 'Chưa có bundle YFaster nào được cài.' 'Yellow' }
    if ($bundles.Count -gt 1) { Say 'CẢNH BÁO: có nhiều bản YFaster cùng lúc -> AutoCAD nạp trùng. Chạy install.cmd -Uninstall rồi cài lại.' 'Yellow' }
    $varKeys = @(Get-ProfileVariableKeys)
    foreach ($i in $installs) {
        $info = $seriesInfo[$i.Series]
        $label = "{0} ({1}{2})" -f $i.Name, $i.Series, $(if ($i.IsCivil) { ', có Civil 3D' } else { '' })
        if (-not $info) {
            Say "  $label : KHÔNG hỗ trợ (bundle chỉ hỗ trợ 2024 R24.3, 2025-2026 R25.x, 2027 R26.0)." 'Yellow'
            continue
        }
        $notes = @()
        foreach ($b in $bundles) {
            $dir = Join-Path $b ("Contents\Windows\" + $info.Dir)
            if (-not (Test-Path (Join-Path $dir 'YFaster.AutoCAD.dll'))) { $notes += "thiếu Contents\Windows\$($info.Dir)\YFaster.AutoCAD.dll"; continue }
            if ($i.IsCivil -and -not (Test-Path (Join-Path $dir 'YFaster.Civil3D.dll'))) {
                $notes += "bundle không có YFaster.Civil3D.dll cho $($info.Dir) -> chỉ có tab YT CAD, KHÔNG có tab YT Civil 3D"
            }
            if ($i.IsCivil -and $i.Series -eq 'R25.0' -and (Test-Path (Join-Path $dir 'YFaster.Civil3D.dll'))) {
                $notes += 'nhóm lệnh Civil 3D được build bằng DLL Civil 3D 2026, có thể không nạp trên 2025 (gõ YT_ABOUT để xem)'
            }
        }
        # AutoCAD 2026 trở đi không nạp từ ProgramData (trừ khi admin bật LoadFromProgramData trong HKLM)
        if (($bundles -contains $machineTarget) -and ($bundles.Count -eq 1) -and ([version]($i.Series.TrimStart('R')) -ge [version]'25.1')) {
            $notes += 'bundle nằm trong ProgramData: bản 2026 trở đi KHÔNG nạp từ đây -> chạy lại install.cmd (bản mới cài vào Program Files)'
        }
        # Tin cậy: bản trong %APPDATA% bắt buộc phải có trong TRUSTEDPATHS
        if ($bundles -contains $userTarget) {
            $mine = @($varKeys | Where-Object { $_.Series -eq $i.Series -and $_.Key -eq $i.Key })
            if ($mine.Count -eq 0) {
                $notes += 'chưa có hồ sơ (chưa mở lần nào) -> TRUSTEDPATHS chưa ghi được: cài mặc định (Program Files) thay vì -CurrentUser'
            } else {
                foreach ($k in $mine) {
                    $tp = (Get-ItemProperty -Path $k.Path -Name 'TRUSTEDPATHS' -ErrorAction SilentlyContinue).TRUSTEDPATHS
                    $ok = @(Split-TrustedPaths $tp | Where-Object { Test-SamePath $_ $userTarget }).Count -gt 0
                    if (-not $ok) { $notes += "hồ sơ '$($k.Profile)' CHƯA tin cậy thư mục bundle" }
                }
            }
        }
        if ($notes.Count -eq 0) { Say "  $label : OK" 'Green' }
        else { Say "  $label :" 'Yellow'; foreach ($n in $notes) { Say "      - $n" 'Yellow' } }
    }
    Say "Nhật ký: $logFile"
}

try {
    if ($Check) { Write-Report; return }

    if ($Uninstall) {
        Assert-AutoCADClosed
        foreach ($t in $allTargets) {
            if (-not (Test-Path $t)) { continue }
            try { Remove-Item $t -Recurse -Force; Say "Đã gỡ: $t" 'Green' }
            catch { Say "Không gỡ được $t (chuột phải install.cmd > Run as administrator rồi chạy -Uninstall): $($_.Exception.Message)" 'Yellow' }
        }
        $n = 0
        foreach ($t in $allTargets) { $n += Set-TrustedPath $t $false }
        if ($n -gt 0) { Say "Đã xóa thư mục bundle khỏi TRUSTEDPATHS ($n lần sửa hồ sơ)." }
        return
    }

    if (-not $Source) { $Source = Find-BundleSource $PSScriptRoot }
    if (-not $Source -or -not (Test-Path (Join-Path $Source 'PackageContents.xml'))) {
        throw "Không tìm thấy thư mục $bundleName (có PackageContents.xml) cạnh script. Hãy GIẢI NÉN toàn bộ file zip (chuột phải > Extract All) rồi mới chạy install.cmd, hoặc chỉ rõ bằng -Source."
    }
    $Source = (Resolve-Path $Source).Path
    $manifest = [xml](Get-Content (Join-Path $Source 'PackageContents.xml') -Raw -Encoding UTF8)
    $version = $manifest.ApplicationPackage.AppVersion
    Assert-AutoCADClosed

    # Thử ghi vào Program Files; không có quyền thì tự chạy lại với quyền Admin (một lần).
    $root = Split-Path -Parent $target
    try {
        New-Item -ItemType Directory -Path $root -Force | Out-Null
        if (Test-Path $target) { Remove-Item $target -Recurse -Force }
        Copy-Item $Source $target -Recurse
    }
    catch {
        # "Access denied": Program Files cần quyền Admin.
        if ($CurrentUser -or $Elevated -or (Test-IsAdmin)) { throw }
        Say ("Không ghi được vào $root (" + $_.Exception.Message + ")") 'Yellow'
        Say "Không đủ quyền ghi $root -> xin quyền Admin (bấm Yes ở hộp thoại UAC)..." 'Yellow'
        $exe = (Get-Process -Id $PID).Path
        $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $PSCommandPath + '"'), '-Source', ('"' + $Source + '"'), '-Elevated')
        $p = Start-Process -FilePath $exe -ArgumentList $argList -Verb RunAs -Wait -PassThru
        Say "Bản chạy quyền Admin kết thúc (mã $($p.ExitCode)). Kết quả chi tiết ở $logFile."
        if ($p.ExitCode -ne 0) { exit $p.ExitCode }
        return
    }
    Get-ChildItem $target -Recurse -File | Unblock-File
    Say "Đã cài YFaster Tools $version vào: $target" 'Green'

    # Tránh nạp trùng: chỉ giữ một vị trí
    foreach ($other in $allTargets | Where-Object { $_ -ne $target }) {
        if (-not (Test-Path $other)) { continue }
        try { Remove-Item $other -Recurse -Force; Say "Đã xóa bản cũ ở $other để không nạp trùng." }
        catch { Say "CẢNH BÁO: còn bản cũ ở $other nhưng không xóa được. AutoCAD có thể nạp trùng." 'Yellow' }
    }

    # Bảo hiểm SECURELOAD = 2: thêm vào TRUSTEDPATHS của hồ sơ người dùng hiện tại
    # (khi chạy bằng quyền Admin của tài khoản khác thì HKCU là của tài khoản đó, không ảnh hưởng gì).
    try {
        $n = Set-TrustedPath $target $true
        if ($n -gt 0) { Say "Đã thêm thư mục bundle vào TRUSTEDPATHS của $n hồ sơ AutoCAD." }
    } catch { Say "Không ghi được TRUSTEDPATHS: $($_.Exception.Message)" 'Yellow' }

    Write-Report
    Say ''
    Say "Mở AutoCAD/Civil 3D: Ribbon có tab 'YT CAD' (và 'YT Civil 3D'). Không thấy thì gõ YT_RIBBON." 'Cyan'
    Say "Nếu AutoCAD hỏi có nạp YFaster không: chọn 'Always load'. Vẫn không thấy: chạy kiem-tra.cmd và gửi file $logFile." 'Cyan'
    if ($Elevated) { Start-Sleep -Seconds 8 }   # cửa sổ Admin tự đóng: để kịp đọc
}
catch {
    Say ("LỖI: " + $_.Exception.Message) 'Red'
    Say "Nhật ký: $logFile"
    if ($Elevated) { Start-Sleep -Seconds 15 }
    exit 1
}
