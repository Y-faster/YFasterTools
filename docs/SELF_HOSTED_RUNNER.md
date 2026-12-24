# Self-hosted runner trên máy Yan (build có Civil 3D)

Workflow `.github/workflows/civil3d.yml` chạy trên máy Windows của Yan để biên dịch `YFaster.Civil3D` với DLL
Civil 3D thật, rồi tải bundle đầy đủ lên tab Actions (artifact `YFaster-civil3d`, giữ 14 ngày).
Workflow `build.yml` (máy GitHub) vẫn chạy như cũ cho `push main` và `pull_request`, không có Civil 3D.

Mọi lệnh dưới đây chạy trong **PowerShell 7 mở bằng "Run as administrator"** trừ khi ghi khác.

## 1. Vì sao cần

- Autodesk không phát hành NuGet cho API Civil 3D (`AeccDbMgd.dll`, `AeccPressurePipesMgd.dll`, `AecBaseMgd.dll`), và giấy phép không cho
  đưa các DLL này lên repo public hay máy GitHub. Máy GitHub-hosted vì vậy chỉ build được `YFaster.Civil3D` **rỗng**.
- Máy Yan có sẵn Civil 3D, nên chỉ ở đó mới biết code Civil 3D có biên dịch được với API thật của 2024 và 2025/2026 hay không.
- Kết quả: mỗi lần push, có ngay một bundle đầy đủ để cài thử, không phải build tay.

## 2. Rủi ro bảo mật với repo public và biện pháp

Rủi ro chính: runner chạy **bất kỳ mã nào** mà workflow đưa cho nó, với quyền của tài khoản chạy runner. Nếu một
người lạ khiến được workflow chạy mã của họ (ví dụ qua pull request từ fork), họ chạy được mã trên máy Yan.

| Biện pháp | Đã làm ở đâu | Chặn được gì |
|---|---|---|
| Workflow chỉ có `push` và `workflow_dispatch`, **không** có `pull_request` / `pull_request_target` | `civil3d.yml` | PR từ fork không bao giờ chạy trên máy Yan. Fork không push được vào repo gốc |
| Điều kiện job `github.event.repository.fork == false && github.repository_owner == 'Y-faster'` | `civil3d.yml` | Bản fork kèm workflow không chạy job này |
| `permissions: contents: read`, `persist-credentials: false` | `civil3d.yml` | Token của job chỉ đọc, và không nằm lại trong `.git/config` trên máy |
| Runner chỉ gắn vào **repo này** (đăng ký ở cấp repo, không ở cấp tổ chức) | Bước cài đặt 3.3 | Repo khác không dùng được máy Yan |
| Settings → Actions → General → mục duyệt workflow từ fork: chọn **"Require approval for all external contributors"** | Yan tự bật (mục 3.1) | Lớp bảo vệ thứ hai: kể cả khi sau này có ai lỡ thêm `pull_request`, PR của người ngoài phải chờ duyệt |
| Runner chạy bằng tài khoản Windows cục bộ **ít quyền** (không phải Administrator, không phải tài khoản Yan) | Bước 3.2 | Nếu có mã lạ lọt vào, nó không đọc được tài liệu của Yan, không cài phần mềm, không sửa hệ thống |
| **Không lưu bí mật** trên máy runner (không SSH key, không token GitHub, không mật khẩu trong biến môi trường) và không tạo GitHub Secrets cho workflow này | Quy ước | Không có gì để lấy cắp |
| `concurrency` + `timeout-minutes: 30` | `civil3d.yml` | Job treo không chiếm máy mãi |
| Ghim `actions/checkout` và `actions/upload-artifact` theo **SHA commit đầy đủ** (kèm chú thích `# v7.x.y`), không dùng tag `@v7` | `civil3d.yml` | Nếu tag của action bên thứ ba bị dời sang mã độc, máy Yan vẫn chạy đúng bản đã ghim. Khi nâng cấp: tra SHA mới (`git ls-remote https://github.com/actions/checkout refs/tags/v7*`) rồi sửa cả SHA lẫn chú thích. Từ 12/2026 các action chạy Node 24, cần runner ≥ 2.327.1 (runner tự cập nhật; nếu job báo lỗi phiên bản thì tải runner mới) |

Rủi ro còn lại (chấp nhận được):

- Người **có quyền ghi** vào repo (Yan và cộng tác viên được mời) push được mã bất kỳ và mã đó chạy trên máy Yan. Chỉ mời người tin cậy.
- Tài khoản ít quyền vẫn đọc được các file mà nhóm `Users` đọc được (ví dụ `C:\Program Files`), và vẫn truy cập được mạng.
- Khi sửa workflow, luôn rà lại: **không bao giờ** thêm `pull_request`, `pull_request_target`, `issue_comment` hay trigger nào mà người ngoài kích hoạt được.

## 3. Cài đặt

### 3.0. Yêu cầu máy

- Windows 10/11 x64, Civil 3D 2024 **và** Civil 3D 2025 hoặc 2026 (cài đặt mặc định vào `C:\Program Files\Autodesk\AutoCAD <năm>\`).
- .NET SDK 8 và 10, Git, PowerShell 7. Kiểm tra:

```powershell
dotnet --list-sdks      # phải có dòng 8.0.x và 10.0.x
git --version
pwsh --version          # 7.x
```

Thiếu thì cài (ví dụ bằng winget):

```powershell
winget install Microsoft.DotNet.SDK.8
winget install Microsoft.DotNet.SDK.10
winget install Git.Git
winget install Microsoft.PowerShell
```

> SDK cài bằng winget/trình cài đặt nằm ở `C:\Program Files\dotnet` và có trong PATH **của hệ thống**,
> nên tài khoản dịch vụ cũng thấy. Không dùng bản cài `dotnet-install.ps1` vào thư mục người dùng.

### 3.1. Bật duyệt workflow từ fork

GitHub → repo `Y-faster/YFasterTools` → **Settings → Actions → General** → mục "Approval for running fork pull request workflows from contributors" →
chọn **Require approval for all external contributors** → **Save**. (Bản giao diện cũ của GitHub gọi là
"Require approval for all outside collaborators".)

### 3.2. Tạo tài khoản Windows cục bộ ít quyền

```powershell
$pw = Read-Host -AsSecureString 'Mật khẩu cho tài khoản ytrunner'
New-LocalUser -Name 'ytrunner' -Password $pw -FullName 'YFaster CI runner' `
    -Description 'Chạy GitHub Actions runner, không phải Admin' -PasswordNeverExpires -UserMayNotChangePassword
Add-LocalGroupMember -Group 'Users' -Member 'ytrunner'
# KHÔNG thêm vào nhóm Administrators.
Get-LocalGroupMember -Group 'Administrators'   # kiểm tra: ytrunner không có trong danh sách
```

Mật khẩu này chỉ dùng một lần ở bước 3.3 (Windows lưu cho dịch vụ). Không ghi vào file.

### 3.3. Tải và đăng ký runner

1. GitHub → repo → **Settings → Actions → Runners → New self-hosted runner** → chọn **Windows**, **x64**.
   Trang này hiện sẵn các lệnh tải (có phiên bản, URL và mã SHA-256 mới nhất) và một **token đăng ký dùng 1 lần, hết hạn sau 1 giờ**.
2. Tạo thư mục và chạy **đúng các lệnh tải trên trang đó** (mẫu dưới chỉ để tham khảo, phiên bản `X.Y.Z` lấy từ trang):

```powershell
New-Item -ItemType Directory -Path 'C:\actions-runner' -Force | Out-Null
Set-Location 'C:\actions-runner'
# Dán lệnh Invoke-WebRequest ... actions-runner-win-x64-X.Y.Z.zip từ trang GitHub
# Dán lệnh kiểm tra hash (Get-FileHash ...) từ trang GitHub
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::ExtractToDirectory("$PWD\actions-runner-win-x64-X.Y.Z.zip", "$PWD")
```

3. Đăng ký runner và cài thành Windows service chạy bằng `ytrunner` (thay `<TOKEN>` bằng token trên trang):

```powershell
Set-Location 'C:\actions-runner'
.\config.cmd --url https://github.com/Y-faster/YFasterTools --token <TOKEN> `
    --name "$env:COMPUTERNAME-civil3d" --labels civil3d --work _work `
    --runasservice --windowslogonaccount ".\ytrunner" --unattended
# config.cmd sẽ hỏi mật khẩu của ytrunner (hoặc thêm --windowslogonpassword nếu muốn, nhưng mật khẩu sẽ nằm trong lịch sử lệnh)
```

   Runner tự có các nhãn `self-hosted`, `Windows`, `X64`; ta thêm `civil3d`. Workflow yêu cầu đủ 4 nhãn.
   Nếu không dùng `--unattended`, `config.cmd` hỏi lần lượt: nhóm runner (Enter = Default), tên, nhãn (`civil3d`),
   thư mục làm việc (Enter), "Run as service?" (**Y**), tài khoản dịch vụ (**.\ytrunner**) và mật khẩu.

4. Kiểm tra dịch vụ:

```powershell
Get-Service 'actions.runner.*' | Format-Table Name, Status, StartType
```

   Trên GitHub (Settings → Actions → Runners) runner phải hiện **Idle** với nhãn `civil3d`.

### 3.4. (Tùy chọn) Chỉ định thư mục DLL Civil 3D

Không cần nếu Civil 3D cài ở thư mục mặc định. Nếu cài chỗ khác, đặt biến môi trường trỏ tới thư mục chứa
`AeccDbMgd.dll` (ví dụ `D:\Autodesk\AutoCAD 2025\C3D`; `AeccPressurePipesMgd.dll` phải ở cùng thư mục; `AecBaseMgd.dll` được tìm ở cùng thư mục hoặc `..\ACA\`).
Cách đơn giản nhất là ghi vào file `.env` của runner rồi khởi động lại dịch vụ:

```powershell
Add-Content 'C:\actions-runner\.env' 'YT_C3D_DIR_R25=D:\Autodesk\AutoCAD 2025\C3D'
Restart-Service 'actions.runner.*'
```

Thứ tự dò của `YFaster.Civil3D.csproj` cho mỗi series: `YT_C3D_DIR_<series>` → `lib\Civil3D\<series>\` →
`C:\Program Files\Autodesk\AutoCAD <năm>\` (R24: 2024; R25: 2025 rồi 2026; R26: 2027). Log build in dòng
`Civil 3D API từ ...` cho biết DLL nào đã được dùng.

## 4. Kiểm tra lần đầu

1. GitHub → tab **Actions** → workflow **civil3d** → **Run workflow** → chọn nhánh `main` → **Run workflow**.
2. Mở job `build-civil3d`, kiểm tra:
   - Bước "Thông tin môi trường" in ra SDK 8.0.x và 10.0.x.
   - Log build có dòng `[net8.0-windows/R25] Civil 3D API từ ...` (và `[net48/R24] ...` nếu máy có Civil 3D 2024).
   - Cuối bước build có bảng "Tóm tắt bundle": `R25: có Civil 3D (bắt buộc)`.
     Hiện workflow **chỉ bắt buộc R25** vì máy runner chưa có Civil 3D 2024 (Yan quyết định 13/12/2026); `R24` báo
     "KHÔNG có Civil 3D" là bình thường trên máy đó. Khi cài Civil 3D 2024, đổi `civil3d.yml` về `-RequireCivil3D R24,R25`.
   - Nếu R25 được build bằng DLL của Civil 3D 2026 (không có 2025), log có cảnh báo: bản R25 có thể không nạp được
     trên Civil 3D 2025. Chưa kiểm chứng; nếu đơn vị dùng 2025, cần thử riêng.
     `R26` báo "KHÔNG có Civil 3D" là bình thường khi chưa cài Civil 3D 2027.
3. Cuối trang chạy, mục **Artifacts** có `YFaster-civil3d`. Tải về, giải nén: được thư mục `YFaster.bundle\` cùng `install.cmd` và `install.ps1`.
   Đóng AutoCAD/Civil 3D, bấm đúp `install.cmd` (chép vào `%ProgramData%\Autodesk\ApplicationPlugins\YFaster.bundle`, thêm TRUSTEDPATHS và gỡ chặn file tải từ Internet).
   Không đổi tên thư mục `YFaster.bundle`: Autoloader chỉ nạp thư mục có đuôi `.bundle`.

## 5. Vận hành

- Máy tắt hoặc runner dừng: job **xếp hàng** (Queued) và tự chạy khi runner online lại. GitHub hủy job xếp hàng quá 24 giờ.
- Push liên tục trên cùng nhánh: job cũ bị hủy, chỉ job mới nhất chạy.
- Tạm ngừng / chạy lại runner:

```powershell
Stop-Service  'actions.runner.*'
Start-Service 'actions.runner.*'
Set-Service   -Name (Get-Service 'actions.runner.*').Name -StartupType Manual   # không tự chạy khi khởi động máy
```

- Cập nhật runner: runner tự cập nhật phiên bản. Cập nhật .NET SDK hay Civil 3D không cần làm gì thêm.
- Dọn ổ đĩa: thư mục `C:\actions-runner\_work` được `clean: true` dọn mỗi lần chạy; NuGet cache nằm trong hồ sơ người dùng `ytrunner`.

## 6. Gỡ runner

1. GitHub → Settings → Actions → Runners → chọn runner → **Remove** → sao chép lệnh và token gỡ.
2. Trên máy (PowerShell Admin):

```powershell
Set-Location 'C:\actions-runner'
.\config.cmd remove --token <TOKEN_GỠ>      # gỡ dịch vụ Windows và hủy đăng ký trên GitHub
Set-Location \
Remove-Item 'C:\actions-runner' -Recurse -Force
Remove-LocalUser -Name 'ytrunner'           # nếu không dùng nữa; xóa thêm C:\Users\ytrunner nếu còn
```

## 7. Xử lý lỗi thường gặp

| Hiện tượng | Nguyên nhân thường gặp | Cách xử lý |
|---|---|---|
| Job đứng ở "Waiting for a runner to pick up this job" | Runner offline, hoặc thiếu nhãn `civil3d` | `Get-Service 'actions.runner.*'`; Settings → Runners kiểm tra trạng thái và nhãn |
| `dotnet: The term 'dotnet' is not recognized` hoặc `pwsh` không tìm thấy | Dịch vụ chạy với PATH của hệ thống; SDK/PowerShell cài theo người dùng | Cài lại bằng winget/trình cài cho toàn máy. Hoặc thêm vào `C:\actions-runner\.env` dòng `PATH=C:\Program Files\dotnet;C:\Program Files\PowerShell\7;...` (giữ nguyên phần PATH cũ), rồi `Restart-Service 'actions.runner.*'` |
| `NETSDK1045` / thiếu SDK 8 hoặc 10 | Thiếu SDK | `winget install Microsoft.DotNet.SDK.8` / `...SDK.10`, khởi động lại dịch vụ |
| `build.ps1 cannot be loaded because running scripts is disabled` | ExecutionPolicy | `Set-ExecutionPolicy -Scope LocalMachine RemoteSigned` (PowerShell Admin) |
| Cảnh báo `Không tìm thấy AeccDbMgd.dll/AecBaseMgd.dll cho Civil 3D R24` (job chỉ đỏ nếu workflow bắt buộc R24) | Civil 3D 2024 cài ở thư mục khác hoặc `ytrunner` không đọc được thư mục cài | Đặt `YT_C3D_DIR_R24` (mục 3.4); kiểm tra quyền: `icacls "C:\Program Files\Autodesk\AutoCAD 2024\C3D\AeccDbMgd.dll"` |
| Job đỏ vì thiếu **R25** | Máy chỉ có Civil 3D 2024, hoặc 2025/2026 cài ở chỗ khác | Đặt `YT_C3D_DIR_R25`. Workflow hiện chỉ bắt buộc R25 |
| Lỗi biên dịch C# trong `YFaster.Civil3D` | Code dùng API không có trong bản Civil 3D đó | Đây đúng là lỗi workflow cần bắt; sửa code |
| `Access to the path ... is denied` trong `_work` | Thư mục bị khóa bởi tiến trình cũ hoặc quyền sai | `Restart-Service 'actions.runner.*'`; kiểm tra `ytrunner` có quyền Modify trên `C:\actions-runner` |
| NuGet restore lỗi mạng | Proxy/tường lửa công ty | Cấu hình proxy cho tài khoản `ytrunner` hoặc trong `.env` (`HTTPS_PROXY=...`) |

## 8. Phương án dự phòng B: build bằng Remote Control

Khi không muốn để runner chạy thường trực (hoặc runner hỏng), có thể build trực tiếp trên máy Yan qua
**Claude Code Remote Control**: Claude mở một phiên trên máy Yan (Yan duyệt trên máy), chạy
`./build/build.ps1 -Configuration Release -RequireCivil3D R25` trong thư mục repo, đọc log và báo kết quả.
Ưu điểm: không có dịch vụ thường trực, không mở đường cho workflow. Nhược điểm: phải có Yan bật máy và duyệt
mỗi lần, không tự động theo push, bundle nằm trên máy Yan chứ không thành artifact trên GitHub.

## 9. Điều chưa kiểm chứng

Tài liệu và workflow được viết và kiểm tra cú pháp trên Linux, **chưa chạy trên máy Windows thật**:

- Chưa chạy `civil3d.yml` trên runner thật; chưa xác nhận DLL Civil 3D 2024/2025/2026 nằm đúng `C3D\` và `ACA\` trên máy Yan.
- Chưa xác nhận `config.cmd --runasservice --windowslogonaccount` tự cấp quyền "Log on as a service" cho `ytrunner`
  (theo tài liệu runner là có; nếu dịch vụ không khởi động, cấp trong `secpol.msc` → Local Policies → User Rights Assignment).
- Tên mục cài đặt duyệt workflow fork trong Settings có thể khác chút tùy giao diện GitHub hiện tại.
- `build/build.ps1` chưa chạy được bằng PowerShell trong môi trường viết tài liệu (không có `pwsh`); đã rà thủ công.
