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
| Civil 3D | Project riêng, tham chiếu DLL từ thư mục cài đặt; plugin chính tự nạp khi phát hiện `AeccDbMgd` trong tiến trình | Một bundle dùng cho cả AutoCAD thuần lẫn Civil 3D, không báo lỗi thiếu DLL |
| Đăng ký lệnh | `[CommandMethod]` + `[RibbonCommand]`, quét bằng reflection | Tên lệnh chỉ khai báo một chỗ; thêm lệnh không phải sửa Ribbon |
| Gọi lệnh từ Ribbon | `SendStringToExecute("_.YT_XXX ")` | Lệnh chạy đúng ngữ cảnh document, có Undo, Enter lặp lại lệnh như lệnh gốc |
| Theme | Đọc `COLORTHEME`, nạp ResourceDictionary theo từng cửa sổ | Plugin không sở hữu `Application` của WPF trong tiến trình AutoCAD |
| Icon | Sinh bằng code (ô màu chuyên ngành + ký tự) | Khung chạy ngay, chưa cần bộ icon; thay bằng PNG/SVG sau |
| Lõi nghiệp vụ | `netstandard2.0`, không phụ thuộc AutoCAD | Unit test chạy trên CI, tái sử dụng cho Revit sau này |

## 3. Đã kiểm chứng

- Build thành công cả 3 target cho `YFaster.Core`, `YFaster.UI`, `YFaster.AutoCAD` (biên dịch với API AutoCAD thật từ NuGet).
- Output không chứa DLL của Autodesk.
- 11 unit test cho lõi (định dạng lý trình, thống kê chiều dài, xuất CSV, nhóm lệnh theo panel) đều đạt.
- `PackageContents.xml` hợp lệ về cú pháp XML.

## 4. Cần kiểm chứng trên máy có AutoCAD/Civil 3D

| # | Hạng mục | Rủi ro | Cách kiểm tra |
|---|---|---|---|
| 1 | `YFaster.Civil3D` chưa được biên dịch (môi trường build không có DLL Civil 3D) | Có thể sai tên thuộc tính API | Build trên máy có Civil 3D, chạy `YT_C3D_TUYEN` |
| 2 | Phát hiện Civil 3D bằng việc `AeccDbMgd` đã nạp ở lần Idle đầu tiên | Nếu Civil 3D nạp module trễ hơn plugin, nhóm lệnh Civil không hiện | Mở Civil 3D, xem tab có nút "Danh sách tuyến"; nếu không, gõ `YT_RIBBON` |
| 3 | Phân giải `YFaster.Core/UI.dll` và pack URI WPF trong tiến trình AutoCAD | Lỗi không tìm thấy assembly/không nạp được theme | Đã thêm `AssemblyResolver` dự phòng; mở `YT_ABOUT` ở cả 2024 và 2025+ |
| 4 | Civil 3D 2026 dùng DLL API của 2025 | Civil 3D đôi khi đổi API giữa các năm dù cùng dòng R | Chạy thử trên Civil 3D 2026; nếu lỗi, thêm target riêng |
| 5 | AutoCAD 2027 (.NET 10) | Bản mới, ít tài liệu | Chạy thử khi có bản cài |
| 6 | Tab mất khi đổi workspace | Đã xử lý qua `WSCURRENT`; còn trường hợp `CUILOAD`/`MENULOAD` | Đổi workspace, nạp lại CUI |
| 7 | Chưa ký số DLL | AutoCAD 2024+ cảnh báo khi nạp DLL không ký nếu `SECURELOAD` = 1 | Đặt bundle trong thư mục tin cậy (`TRUSTEDPATHS`) hoặc ký số mã nguồn |

## 5. Ngoài phạm vi v0.1

Revit, bộ icon thiết kế, đa ngôn ngữ, cập nhật tự động, bộ cài MSI, ghi log ra file, cấu hình người dùng.
