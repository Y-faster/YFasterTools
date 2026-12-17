# Giao diện chung WinForms/palette: phương án để chọn

Bản xem trước 3 phương án (cùng màn: palette tuyến, hộp thoại rải cọc không khóa, tiến trình xuất Excel, thông báo hoàn thành):
https://claude.ai/artifact/KNpeWGT5kW9yfEkMU4L7Eo

| | A · Glass Liquid | B · Meridian Engineering | C · Theo AutoCAD |
|---|---|---|---|
| Nguồn | Tạm diễn giải, chờ token gốc của app KCAD | Design system Meridian của Yan (tokens.css) | ThemeHelper hiện tại, theo COLORTHEME |
| Nền / bề mặt | kính mờ rgba(22,34,52,.40), viền trắng 16%, vệt sáng trên | #0b0d14 / thẻ #141827, viền #242b3e | #3B4453 / ô #2B313B |
| Nhấn | xanh ngọc #38BDF8 | tím #8B5CF6 | xanh Autodesk #1E88E5 |
| Bo góc | 14 (hộp thoại), 9–10 (control) | 10 / 6 | 4 / 2–3 |
| Chế độ sáng | cần thiết kế thêm | chỉ tối | có sẵn (sáng/tối theo AutoCAD) |

## Giới hạn kỹ thuật cần biết trước khi chọn A

- WinForms không có kính mờ thật cho từng control. Làm được:
  - Form nổi (top-level) trên Windows 11 22H2+: nền Acrylic/Mica qua `DwmSetWindowAttribute(DWMWA_SYSTEMBACKDROP_TYPE = 38)`. Windows 10 không có, phải lùi về nền đặc.
  - Palette (PaletteSet) là cửa sổ con của AutoCAD nên DWM không làm mờ được: kính chỉ là giả lập (nền bán trong vẽ tay + vệt sáng), không thấy bản vẽ phía sau.
  - TextBox, ComboBox, DataGridView vẫn vẽ nền đặc; phải tự vẽ (owner-draw) để bo góc và đồng bộ.
- Nếu muốn kính mờ đúng nghĩa ở palette, phải chuyển phần đó sang WPF (PaletteSet nhận được WPF qua `AddVisual`), trái với quyết định dùng WinForms.
- Độ tương phản chữ trên kính phụ thuộc bản vẽ phía sau: cần lớp nền tối tối thiểu ~40% để chữ 12px đạt 4.5:1.

## Quy tắc chung áp cho mọi phương án

1. Mọi hộp thoại mở bằng `Application.ShowModelessDialog` (không khóa màn hình), lệnh thao tác bản vẽ chạy qua `DocumentLock` + `SendStringToExecute` hoặc `Idle`, có nút "Chọn trên màn hình".
2. Mọi lệnh xuất Excel: chạy nền (`Task` + `IProgress<T>`), hộp tiến trình có Hủy, xong thì báo số sheet/dòng/đường dẫn và hỏi "Mở tệp / Mở thư mục / Để sau".
3. Token đặt tập trung trong `YFaster.UI/Design/` (một lớp `DesignTokens` cho mỗi phương án), form chỉ dùng tên token, không mã màu rời.

## Đã chọn: phương án A (Yan, 2026-12-17) — phần đã làm

Mặc định `ThemeHelper.Style = UiStyle.Glass`, nên mọi form kế thừa `YTFormBase` tự đổi sang Glass; đặt `UiStyle.AutoCad` để quay về kiểu cũ.

| Tệp | Nội dung |
|---|---|
| `YFaster.UI/Design/GlassTokens.cs` | Toàn bộ token (màu, bo góc, kích thước, font). **Bản tạm**, chỉnh khi có token gốc KCAD. |
| `YFaster.UI/Design/GlassRenderer.cs` | Vẽ nền phía sau kính, khối kính, bo góc, chọn font Segoe UI Variable / Segoe UI. |
| `YFaster.UI/Design/GlassTheme.cs` | Áp token cho control gốc (TextBox, ComboBox, DataGridView, ToolStrip...). Tag: `muted`, `primary`, `title`. |
| `YFaster.UI/Design/GlassHost.cs` | UserControl gốc cho palette (PaletteSet) tự vẽ nền kính. |
| `YFaster.UI/Controls/GlassPanel.cs`, `GlassButton.cs`, `GlassProgressBar.cs` | Thẻ kính, nút (Primary/Secondary/Subtle), thanh tiến trình. |
| `YFaster.UI/Forms/ExportRunner.cs` + `ExportProgressForm` + `ExportDoneForm` | Xuất tệp chạy nền, hộp tiến trình có Hủy, xong hỏi Mở tệp / Mở thư mục / Để sau; ghi tệp tạm rồi chép đè, tệp đang mở trong Excel thì hỏi Thử lại. |
| `YFaster.AutoCAD/Infrastructure/UiHost.cs` | `ShowModeless` (không modal, mỗi form một cửa sổ), `RunOnDocument` (khóa tài liệu), `Pick` (chọn trên màn hình từ form không modal). |
| Lệnh `YT_GIAODIEN` (tab YT CAD › Hệ thống) | Form mẫu để duyệt giao diện trên Civil 3D. |

`TableResultForm` (bảng kết quả dùng chung) đã xuất .xlsx qua `ExportRunner`.

Ảnh chụp (Mono trên Linux, ComboBox/NumericUpDown của Mono khác Windows):

![Mẫu giao diện](img/1_mau-giao-dien.png)
![Tiến trình xuất Excel](img/2_tien-trinh-xuat-excel.png)
![Xuất xong, hỏi mở tệp](img/3_xuat-xong-hoi-mo-tep.png)

### Việc còn lại (theo từng bộ môn, PR riêng)
- Đổi `AcApp.ShowModalDialog(form)` sang `UiHost.ShowModeless(...)` trong lệnh KS, SN, GT, TN, CAD; nút sửa bản vẽ bọc `UiHost.RunOnDocument`.
- Thay nút/thanh tiến trình gốc trong form bộ môn bằng `GlassButton`/`GlassProgressBar` để đồng bộ hẳn.
- Chế độ sáng cho Glass: chưa làm (hiện luôn tối).
