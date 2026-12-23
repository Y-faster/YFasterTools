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
| `YFaster.UI/Design/GlassTokens.cs` | Toàn bộ token (màu, bo góc, kích thước, font), theo design system KCAD đã chỉnh cho AutoCAD (mục dưới). |
| `YFaster.UI/Design/GlassRenderer.cs` | Vẽ nền phía sau kính, khối kính, bo góc, chọn font Segoe UI Variable / Segoe UI. |
| `YFaster.UI/Design/GlassTheme.cs` | Áp token cho control gốc (TextBox, ComboBox, DataGridView, ToolStrip...). Tag: `muted`, `primary`, `title`. |
| `YFaster.UI/Design/GlassHost.cs` | UserControl gốc cho palette (PaletteSet) tự vẽ nền kính. |
| `YFaster.UI/Controls/GlassPanel.cs`, `GlassButton.cs`, `GlassProgressBar.cs` | Thẻ kính, nút (Primary/Secondary/Subtle), thanh tiến trình. |
| `YFaster.UI/Forms/ExportRunner.cs` + `ExportProgressForm` + `ExportDoneForm` | Xuất tệp chạy nền, hộp tiến trình có Hủy, xong hỏi Mở tệp / Mở thư mục / Để sau; ghi tệp tạm rồi chép đè, tệp đang mở trong Excel thì hỏi Thử lại. |
| `YFaster.AutoCAD/Infrastructure/UiHost.cs` | `ShowModeless` (không modal, mỗi form một cửa sổ), `RunOnDocument` (khóa tài liệu), `Pick` (chọn trên màn hình từ form không modal). |
| Lệnh `YT_GIAODIEN` (tab YT CAD › Hệ thống) | Form mẫu để duyệt giao diện trên Civil 3D. |

`TableResultForm` (bảng kết quả dùng chung) đã xuất .xlsx qua `ExportRunner`.

**Một đường xuất Excel (23/12, sau khi gộp main):** `ExcelExport.SaveWithProgress(owner, path, () => workbook)` dựng workbook rồi giao `ExportRunner` ghi nền. `GtExcelExport.SaveWithProgress` (Giao thông, Thoát nước) giờ chỉ gọi lại hàm này, hộp `GtProgressDialog` đổi sang Glass. `TableResultForm` luôn xuất .xlsx có tiến trình (`ExportWithProgress` giữ lại cho tương thích, không còn tác dụng). `ExportRunner` không phụ thuộc SynchronizationContext (báo tiến trình bằng `BeginInvoke` lên hộp tiến trình), chạy đúng cả khi gọi từ ngữ cảnh lệnh AutoCAD.

**Tự giãn theo cỡ chữ (bài học 20/12):** `GlassButton` tự đo chữ một dòng (`GetPreferredSize`), hộp tiến trình, hộp xuất xong và form `YT_GIAODIEN` dựng bằng `TableLayoutPanel`/`FlowLayoutPanel` AutoSize, không tọa độ cứng. Đã chụp kiểm ở cỡ chữ 9 pt và 11,25 pt (≈ chữ máy Yan to hơn 1,25 lần): không chồng chữ.

Ảnh chụp (Mono trên Linux, ComboBox/NumericUpDown của Mono khác Windows):

![Mẫu giao diện](img/1_mau-giao-dien.png)
![Mẫu giao diện, chữ 125%](img/1b_mau-giao-dien-chu-125.png)
![Tiến trình xuất Excel](img/2_tien-trinh-xuat-excel.png)
![Xuất xong, hỏi mở tệp](img/3_xuat-xong-hoi-mo-tep.png)

### Việc còn lại (theo từng bộ môn, PR riêng)
- Đổi `AcApp.ShowModalDialog(form)` sang `UiHost.ShowModeless(...)` trong lệnh KS, SN, CAD còn modal; nút sửa bản vẽ theo quy ước CLAUDE.md (`ExecuteInCommandContextAsync`, như `GiaoThongCommands.cs`). `UiHost.RunOnDocument` (khóa tài liệu) chỉ dùng cho thao tác ngắn không cần ngữ cảnh lệnh.
- Thay nút/thanh tiến trình gốc trong form bộ môn bằng `GlassButton`/`GlassProgressBar` để đồng bộ hẳn.
- Chế độ sáng cho Glass: chưa làm (hiện luôn tối).

## Đối chiếu design system KCAD với AutoCAD/Civil 3D (17/12/2026)

Nguồn: "Design system cho app kiểm toán áo đường" (duyệt 10/12/2026): nền than chì #111316, kính rgba(30,33,38,.40) mờ 24 px, mực #eef1f4 / #aab3bd, cam đất #b9521a chỉ cho thao tác, Plus Jakarta Sans, bo 30/18/10–12/99, hàng 28–32 px.

Màu AutoCAD dùng để đo (giao diện tối 2024+): vùng vẽ #212830, panel/ribbon #3B4453; giao diện sáng: panel #F5F6F7, vùng vẽ trắng. Tỷ lệ tương phản theo WCAG 2.1 (chữ ≥ 4,5:1; viền, nút ≥ 3:1).

| Cặp màu | Tỷ lệ | Kết luận |
|---|---|---|
| Chữ #eef1f4 / nhãn #aab3bd trên kính (nền than chì) | 15,6 / 8,3 | Đạt |
| Chữ / nhãn trên kính tại điểm sáng nhất #36404d | 11,1 / 5,9 | Đạt |
| Chữ trắng trên nút cam #b9521a | 4,9 | Đạt (sát), không làm nhạt cam |
| Nút cam so với nền kính | 3,6 | Đạt |
| Chữ cam #f29a5e trên ô nhập #23272d | 6,8 | Đạt |
| Cửa sổ #111316 so với vùng vẽ tối #212830 | **1,25** | **Không đạt**: form nổi chìm vào bản vẽ → thêm viền cửa sổ #6B7480 (3,1:1 với vùng vẽ) |
| Cửa sổ so với panel AutoCAD #3B4453 | 1,9 | Palette tối hơn hẳn ribbon; chấp nhận (KCAD chỉ có giao diện tối), viền tách khối |
| Kính THẬT .40 đặt trên vùng vẽ trắng (nếu dùng Acrylic/Mica) | chữ **2,1**, nhãn **1,1** | **Không đạt** → giữ kính giả lập (nền vẽ sẵn), không cho bản vẽ hiện xuyên qua |
| Viền ô nhập #66707c so với kính | ≈ 3,5 | Đạt (viền KCAD trắng 16% chỉ 1,3:1, không đủ cho control nhập) |
| Dòng chọn #472D20 (cam 28% trên plate): chữ / nhãn | 11,1 / 5,9 | Đạt |
| Trạng thái đạt #4ade80, sát ngưỡng #fbbf24, không đạt #f87171 trên kính | 10,1 / 10,6 / 6,4 | Đạt, độ sáng khác nhau |

### Token đã chỉnh so với KCAD
| Hạng mục | KCAD (web) | YFaster (WinForms trong AutoCAD) | Lý do |
|---|---|---|---|
| Kính | backdrop-filter thật | Kính giả lập trên nền gradient vẽ sẵn | Control gốc vẽ GDI bị thủng; kính thật trên vùng vẽ trắng chỉ 2,1:1 |
| Viền cửa sổ | không có | #6B7480 (DWM, Windows 11) | Form nổi trên vùng vẽ tối chỉ 1,25:1 |
| Viền ô nhập | trắng 16% | #66707C | Control nhập cần ≥ 3:1 |
| Bo góc cửa sổ | 30 | Theo Windows 11 (8) | Cửa sổ thường không bo 30 được nếu không tự vẽ khung (mất snap, resize) |
| Bo thẻ / ô nhập / nút | 18 / 10–12 / 99 | 14–16 / 10 / 99 | Hộp thoại rộng ~440 px, 18 quá lớn |
| Font | Plus Jakarta Sans 13 px | Plus Jakarta Sans nếu máy đã cài, không thì Segoe UI Variable / Segoe UI 9 pt | Windows không có sẵn Plus Jakarta; TextRenderer (GDI) không dùng được font nhúng |
| Nút | 34 px | 32 px | Khớp mật độ palette AutoCAD |
| Màu trạng thái | chưa có mã | #4ade80 / #fbbf24 / #f87171, luôn kèm chữ | Tách với màu đào (đỏ ACI 1) / đắp (vàng ACI 2) trên bản vẽ: đó là màu bản vẽ, không dùng token giao diện |
| Giao diện sáng (COLORTHEME=1) | không có | Chưa làm, form vẫn tối | Theo quyết định số 5 của KCAD; tương phản cửa sổ/ribbon sáng 17:1, đạt nhưng tương phản mạnh |
