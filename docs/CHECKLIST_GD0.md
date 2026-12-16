# Checklist nghiệm thu GĐ0 (15–30 phút)

Chạy trên **Civil 3D 2024** và **Civil 3D 2025 hoặc 2026**. Ghi "Đạt" / "Không" vào 2 cột cuối; bước nào "Không"
thì ghi lỗi theo mục "Ghi lỗi" ở cuối.

## Chuẩn bị

- Bundle v0.2.0 có nhóm lệnh Civil 3D: tải artifact `YFaster-civil3d` ở tab Actions (workflow `civil3d`),
  hoặc build trên máy: `./build/build.ps1 -Configuration Release -RequireCivil3D R25` (thêm `R24` khi máy có Civil 3D 2024).
- Máy runner hiện chỉ có Civil 3D 2026: tạm thời chỉ thử cột 2025/2026; cột 2024 để trống đến khi có máy cài 2024.
- 2 bản vẽ: (A) có **ít nhất 2 Alignment**, ghi lại tên và chiều dài từ Properties; (B) **không có** Alignment.
- Đóng hết AutoCAD/Civil 3D trước khi cài.

## Bảng kiểm tra

| # | Bước | Kết quả mong đợi | 2024 Đạt/Không | 2025/2026 Đạt/Không |
|---|---|---|---|---|
| 1 | Cài bundle: `./build/build.ps1 -Install` **hoặc** giải nén artifact rồi bấm đúp `install.cmd` (tự chép vào `%ProgramData%\Autodesk\ApplicationPlugins\YFaster.bundle`; bên trong có `PackageContents.xml` và `Contents\`) | Thư mục có `Contents\Windows\R24`, `R25`; `R25` có `YFaster.Civil3D.dll` (`R24` chỉ có khi build trên máy có Civil 3D 2024); `Contents\Resources\standards.vi.json` | | |
| 2 | Mở AutoCAD/Civil 3D. Nếu hỏi nạp DLL không ký: chọn "Always Load". Gõ `SECURELOAD` và `TRUSTEDPATHS` ghi lại giá trị | Plugin nạp, không có lỗi đỏ ở dòng lệnh. Nếu bị chặn: thêm `%APPDATA%\Autodesk\ApplicationPlugins\YFaster.bundle\...` vào `TRUSTEDPATHS` | | |
| 3 | Mở **AutoCAD thuần** (biểu tượng AutoCAD, không phải Civil 3D) nếu có | Chỉ có tab **"YT CAD"** với panel **Thống kê** và **Hệ thống**; không có tab "YT Civil 3D" | | |
| 4 | Mở **Civil 3D** | Có thêm tab **"YT Civil 3D"** đứng **trước** tab "YT CAD", có panel **Giao thông** (nút Danh sách tuyến). Không còn nút "Đang phát triển" | | |
| 5 | Bản vẽ (A): bấm nút Danh sách tuyến hoặc gõ `YT_C3D_TUYEN` | Bảng có đủ các Alignment, đúng tên; lý trình dạng `Km0+000.00`; Chiều dài (m) khớp Properties; dòng lệnh in tổng số tuyến và tổng chiều dài | | |
| 5b | Bản vẽ có tuyến dùng **Station Equation** (nếu có; không có thì ghi "—"): `YT_C3D_TUYEN`, so lý trình đầu/cuối trong bảng với Civil 3D (Alignment Properties → Station Control) | Bảng hiện dùng lý trình **thô** (`StartingStation`/`EndingStation`, chưa áp Station Equation). Ghi nhận tuyến nào lệch và lệch bao nhiêu để xử lý ở vòng sau | | |
| 6 | Bản vẽ (B): `YT_C3D_TUYEN` | Báo không có tuyến (ở dòng lệnh hoặc bảng rỗng), không lỗi, không treo | | |
| 7 | Vẽ vài Line/Polyline/Arc trên 2 layer, gõ `YT_TONGDAI`, chọn đối tượng | Bảng tổng chiều dài theo layer, số liệu đúng | | |
| 8 | `YT_ABOUT` | Form WinForms hiện phiên bản 0.2.0, môi trường, link GitHub mở được; Esc đóng form | | |
| 9 | Đổi `COLORTHEME` 0 ↔ 1, mở lại `YT_ABOUT` và `YT_TONGDAI` | Theme 0: form tối; theme 1: form sáng; chữ đọc rõ | | |
| 10 | Windows Settings → Display → Scale 125% rồi 150% (đăng xuất/đăng nhập nếu Windows yêu cầu), mở lại form | Chữ, nút, bảng không bị cắt, không chồng lên nhau | | |
| 11 | Trong form bảng (bước 5 hoặc 7): **Sao chép (Excel)** rồi dán vào Excel | Đúng cột, tiếng Việt đúng dấu | | |
| 12 | **Xuất CSV...**, lưu rồi mở bằng Excel (nhấp đúp) | Tiếng Việt đúng dấu (không ra `Táº¡`), đúng cột | | |
| 13 | `YT_DANHMUC` | Dòng lệnh in đường dẫn và số lệnh. File `%LOCALAPPDATA%\YFaster\catalog.json` có mục `YT_C3D_TUYEN` kèm `inputSchema` | | |
| 14 | Mở `%LOCALAPPDATA%\YFaster\journal.log` | Có dòng cho `YT_C3D_TUYEN` (thời điểm, thành công) | | |
| 15 | Đổi workspace (`WSCURRENT` hoặc nút bánh răng ở thanh trạng thái), rồi gõ `YT_RIBBON` | Tab "YT CAD" (và "YT Civil 3D" trong Civil 3D) hiện lại, không bị nhân đôi | | |
| 16 | (Máy có Visual Studio) Mở `YFaster.sln`, nhấp đúp `src/YFaster.UI/Forms/TableResultForm.cs` | Designer mở được, thấy bố cục form, không báo lỗi | — | — |

## Ghi lỗi

Với mỗi bước "Không", gửi:

1. Số bước, phiên bản (ví dụ Civil 3D 2025 Update 2, xem `ABOUT`), giá trị `COLORTHEME`, mức Scale màn hình.
2. **Ảnh chụp** màn hình chỗ lỗi (cả form/Ribbon và dòng lệnh).
3. **Toàn bộ nội dung dòng lệnh** liên quan: F2 mở cửa sổ văn bản, chọn hết, sao chép.
4. File `%LOCALAPPDATA%\YFaster\journal.log` (và `catalog.json` nếu lỗi ở bước 13).
5. Với lỗi cài đặt/nạp plugin: kết quả lệnh `APPAUTOLOADER` → `List`, và giá trị `SECURELOAD`, `TRUSTEDPATHS`.

Không gửi bản vẽ dự án; nếu cần bản vẽ để tái hiện, tạo bản vẽ thử nhỏ không có số liệu dự án.
