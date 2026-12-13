# Giả định kỹ thuật, quyết định thiết kế và rủi ro

## 1. Phiên bản và .NET (đã kiểm tra)

Đối chiếu trực tiếp với gói NuGet chính thức `AutoCAD.NET` của Autodesk (thư mục `lib/` trong từng gói):

| Gói NuGet | Framework trong gói | Sản phẩm |
|---|---|---|
| `AutoCAD.NET 24.3.0` | `net47` (chạy trên .NET Framework 4.8) | AutoCAD 2024 |
| `AutoCAD.NET 25.0.1` | `net8.0` | AutoCAD 2025 (R25.0), dùng cho cả 2026 (R25.1) |
| `AutoCAD.NET 26.0.0` | `net10.0` | AutoCAD 2027 (R26.0) |

Quyết định: build target 2026 bằng API 2025. AutoCAD giữ tương thích nhị phân trong cùng một dòng R (R25.x),
nên một DLL chạy được cho cả hai năm. Nếu cần API mới chỉ có trong 2026, tách thêm target dùng gói `25.1.x`.

## 2. Quyết định thiết kế

| Vấn đề | Lựa chọn | Lý do |
|---|---|---|
| Đa phiên bản | Multi-target `net48;net8.0-windows;net10.0-windows` trong 1 project | Một mã nguồn, mỗi target một thư mục trong bundle, `PackageContents.xml` chọn theo `SeriesMin/Max` |
| Phụ thuộc AutoCAD | NuGet `AutoCAD.NET` với `ExcludeAssets=runtime` | Build được trên mọi máy và CI mà không cần cài AutoCAD; không copy DLL Autodesk ra output |
| Civil 3D | Project riêng tham chiếu `YFaster.AutoCAD` (`Private=false`); DLL API dò theo `YT_C3D_DIR_<series>` → `lib/Civil3D/<series>` → thư mục cài đặt (R25: 2025 rồi 2026); plugin chính tự nạp khi phát hiện `AeccDbMgd` trong tiến trình | Một bundle dùng cho cả AutoCAD thuần lẫn Civil 3D, không báo lỗi thiếu DLL |
| Build Civil 3D trên CI | Self-hosted runner trên máy Yan (`civil3d.yml`, chỉ `push`/`workflow_dispatch`, `-RequireCivil3D R25`, tạm bỏ R24 vì máy runner chưa có Civil 3D 2024); `build.yml` trên máy GitHub vẫn chạy cho PR | DLL Civil 3D không được đưa lên repo public/máy GitHub; PR từ fork không bao giờ chạy trên máy Yan |
| Giao diện | WinForms (`YTFormBase`, `ResultGrid`, `TableResultForm`, `AboutForm`), viết kiểu Designer | Yan sửa được bằng Visual Studio Designer; ít rủi ro nạp tài nguyên XAML/pack URI trong tiến trình AutoCAD |
| Ribbon | 2 tab theo `RibbonLayout.Build`: "YT Civil 3D" (chỉ khi Civil 3D đã nạp, đứng trước) và "YT CAD"; panel rỗng ẩn | AutoCAD thuần không thấy nút Civil 3D; không còn nút "Đang phát triển" |
| Lớp dịch vụ | `CommandService<TIn,TOut>` + `ServiceRunner` (transaction, `dryRun`, nhật ký `journal.log`); `YT_DANHMUC` xuất `catalog.json` kèm JSON schema | Chuẩn bị cho AI agent/MCP gọi lệnh không qua giao diện (phương án C) |
| Ngưỡng tiêu chuẩn | `config/standards.vi.json`, mọi giá trị `null` + `ChuaDoiChieu`, đóng vào `Contents/Resources/` | Không tự suy đoán số liệu TCVN/QCVN; điền khi đã đối chiếu toàn văn |
| Đăng ký lệnh | `[CommandMethod]` + `[RibbonCommand]`, quét bằng reflection | Tên lệnh chỉ khai báo một chỗ; thêm lệnh không phải sửa Ribbon |
| Gọi lệnh từ Ribbon | `SendStringToExecute("_.YT_XXX ")` | Lệnh chạy đúng ngữ cảnh document, có Undo, Enter lặp lại lệnh như lệnh gốc |
| Theme | `ThemeHelper` (WinForms) tô màu đệ quy; `IsDark` theo `COLORTHEME` (0 = tối) | Không phụ thuộc ResourceDictionary WPF |
| Icon | `IconFactory` sinh `System.Drawing.Bitmap` (ô màu chuyên ngành + ký tự), chuyển sang `ImageSource` WPF cho nút Ribbon | Ribbon AutoCAD vẫn là WPF; một nguồn icon cho cả form và Ribbon. Thay bằng PNG/SVG sau |
| Lõi nghiệp vụ | `netstandard2.0`, không phụ thuộc AutoCAD | Unit test chạy trên CI, tái sử dụng cho Revit sau này |

## 3. Đã kiểm chứng

GĐ0 (trên Linux, không có AutoCAD): solution build 0 lỗi với `YFaster.Civil3D` rỗng; logic dò DLL Civil 3D
(biến môi trường, `lib/Civil3D`, `..\ACA\`, thư mục cài dự phòng 2026) kiểm bằng file giả trong `/tmp`;
cú pháp YAML của 2 workflow và XML của `PackageContents.xml`.

v0.1:

- Build thành công cả 3 target cho `YFaster.Core`, `YFaster.UI`, `YFaster.AutoCAD` (biên dịch với API AutoCAD thật từ NuGet).
- Output không chứa DLL của Autodesk.
- 11 unit test cho lõi (định dạng lý trình, thống kê chiều dài, xuất CSV, nhóm lệnh theo panel) đều đạt.
- `PackageContents.xml` hợp lệ về cú pháp XML.

## 4. Cần kiểm chứng trên máy có AutoCAD/Civil 3D

| # | Hạng mục | Rủi ro | Cách kiểm tra |
|---|---|---|---|
| 1 | `YFaster.Civil3D` chưa được biên dịch với DLL Civil 3D thật | Có thể sai tên thuộc tính API | Workflow `civil3d` trên self-hosted runner (R25 đã build được bằng DLL 2026 ngày 13/12/2026; R24 chưa kiểm chứng do máy không có Civil 3D 2024), rồi chạy `YT_C3D_TUYEN` |
| 2 | Phát hiện Civil 3D bằng việc `AeccDbMgd` đã nạp ở lần Idle đầu tiên | Nếu Civil 3D nạp module trễ hơn plugin, nhóm lệnh Civil không hiện | Mở Civil 3D, xem tab "YT Civil 3D" có nút "Danh sách tuyến"; nếu không, gõ `YT_RIBBON` |
| 3 | Phân giải `YFaster.Core/UI.dll` (và `YFaster.AutoCAD.dll` khi nạp `YFaster.Civil3D.dll`) trong tiến trình AutoCAD | Lỗi không tìm thấy assembly | Đã thêm `AssemblyResolver` dự phòng; mở `YT_ABOUT` ở cả 2024 và 2025+ |
| 4 | Civil 3D 2026 dùng DLL API của 2025 | Civil 3D đôi khi đổi API giữa các năm dù cùng dòng R | Chạy thử trên Civil 3D 2026; nếu lỗi, thêm target riêng |
| 5 | AutoCAD 2027 (.NET 10) | Bản mới, ít tài liệu | Chạy thử khi có bản cài |
| 6 | Tab mất khi đổi workspace | Đã xử lý qua `WSCURRENT`; còn trường hợp `CUILOAD`/`MENULOAD` | Đổi workspace, nạp lại CUI |
| 7 | Chưa ký số DLL | AutoCAD 2024+ cảnh báo khi nạp DLL không ký nếu `SECURELOAD` = 1 | Đặt bundle trong thư mục tin cậy (`TRUSTEDPATHS`) hoặc ký số mã nguồn |
| 8 | Self-hosted runner chưa chạy thật (dịch vụ dưới tài khoản ít quyền, PATH `dotnet`/`pwsh`, ExecutionPolicy) | Job xếp hàng mãi hoặc đỏ vì môi trường | `docs/SELF_HOSTED_RUNNER.md` mục 4 và 7 |
| 9 | `build.ps1` (`-RequireCivil3D`, copy `standards.vi.json`, tóm tắt) chưa chạy bằng PowerShell | Lỗi cú pháp/logic PowerShell | Chạy workflow `civil3d` bằng `workflow_dispatch` |
| 10 | Form WinForms trong tiến trình AutoCAD: theme theo `COLORTHEME`, DPI 125/150%, Designer VS | Chữ bị cắt, màu sai, Designer không mở | `docs/CHECKLIST_GD0.md` bước 8–10, 16 |
| 11 | Bitmap → `ImageSource` cho Ribbon, 2 tab, `YT_RIBBON` sau đổi workspace | Nút không có ảnh, tab nhân đôi/mất | Checklist bước 3, 4, 15 |
| 12 | `ServiceRunner`, `journal.log`, `YT_DANHMUC`/`catalog.json` | Không ghi được file, schema sai | Checklist bước 13, 14 |
| 13 | Bản build R25 dùng DLL dự phòng của AutoCAD 2026 (máy build không có Civil 3D 2025) | `YFaster.Civil3D.dll` R25 tham chiếu API 2026, có thể không nạp được trên Civil 3D 2025 (chưa kiểm chứng). Build in cảnh báo `WarnCivil3DFallback2026` | Ưu tiên build R25 bằng DLL 2025 (`YT_C3D_DIR_R25` hoặc `lib/Civil3D/R25`); nếu buộc dùng 2026, chạy thử `YT_C3D_TUYEN` trên Civil 3D 2025 trước khi phát hành |

## 5. Ngoài phạm vi GĐ0 (v0.2)

Revit, bộ icon thiết kế, đa ngôn ngữ, cập nhật tự động, bộ cài MSI, cầu nối MCP thật (mới có danh mục lệnh và lớp
dịch vụ), giá trị ngưỡng tiêu chuẩn (chờ đối chiếu), tính toán chuyên ngành (GĐ1–GĐ3).
