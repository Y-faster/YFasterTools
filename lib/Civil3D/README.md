# DLL tham chiếu Civil 3D (không commit)

Autodesk không phát hành NuGet cho API Civil 3D. Để build `YFaster.Civil3D` trên máy không cài Civil 3D
(hoặc để cố định phiên bản API), copy 3 file sau từ máy có cài đặt vào đúng thư mục:

| Thư mục | Lấy từ |
|---|---|
| `R24/` | `C:\Program Files\Autodesk\AutoCAD 2024\C3D\AeccDbMgd.dll`, `...\AutoCAD 2024\C3D\AeccPressurePipesMgd.dll` và `...\AutoCAD 2024\ACA\AecBaseMgd.dll` |
| `R25/` | như trên với `AutoCAD 2025` (dùng chung cho 2025 và 2026) |
| `R26/` | như trên với `AutoCAD 2027` |

Nếu thư mục trống, MSBuild tự tìm ở thư mục cài đặt mặc định; không có thì bỏ qua nhóm lệnh Civil 3D cho phiên bản đó.
`.gitignore` đã chặn `*.dll` trong thư mục này (DLL thuộc bản quyền Autodesk).
