# Đặc tả CAD đợt 1 — Thống kê, In ấn (tab YT CAD)

Phạm vi: 4 lệnh P1 còn lại của khối CAD trong kế hoạch triển khai (`YT_DIENTICH` đã có từ GĐ1). Chạy song song với San nền v2,
Giao thông, Thoát nước. Quy tắc chung giữ như `GD0-dac-ta.md`: Core `netstandard2.0` không PackageReference, tên lệnh `YT_`
qua `CommandNameRules`, mọi lệnh có dịch vụ headless `CommandService<TIn,TOut>`, giao diện WinForms trong `YFaster.UI`
(không tham chiếu AutoCAD).

**Chạy được cả AutoCAD thuần và Civil 3D:** chỉ dùng API AutoCAD (`acdbmgd`, `acmgd`, `accoremgd`), không cờ
`RequiresCivil3D`. Không đụng file chung: chỉ thêm file trong các thư mục mới `Core/Cad/`, `AutoCAD/CadTools/`, `UI/Cad/`,
`tests/.../Cad*Tests.cs`. Riêng `Core/Export/XlsxReader.cs` là file mới, đặt cạnh `XlsxWriter` để các module khác dùng lại.

## Lệnh

| Lệnh | Panel | Ghi bản vẽ | Dịch vụ / DTO | Việc làm |
|---|---|---|---|---|
| `YT_DEMBLOCK` | Thống kê | Không | `BlockCountService` / `BlockCountInput` → `BlockCountResult` | Đếm block theo tên (cả block động), layer, giá trị thuộc tính; xuất Excel |
| `YT_KHUNGTEN` | In ấn | Có | `TitleBlockReadService` / `TitleBlockReadInput` → `TitleBlockReadResult`; `TitleBlockWriteService` / `TitleBlockWriteInput` → `TitleBlockWriteResult` | Sửa thuộc tính khung tên mọi tờ trên một bảng, đánh số tờ, xuất/nhập Excel, ghi lại bản vẽ |
| `YT_IN_PDF` | In ấn | Không sửa đối tượng (tạm đổi layout hiện hành nên dịch vụ khai báo `Write`) | `PlotPdfService` / `PlotPdfInput` → `PlotPdfResult` | In PDF hàng loạt theo layout hoặc theo khung tên trong Model, gộp 1 tệp hoặc mỗi tờ 1 tệp |
| `YT_CAIDAT` | Hệ thống | Không (ghi tệp cài đặt) | — | Cài đặt chung khối CAD (máy in PDF, nét in, thư mục, mẫu tên tệp, tên block khung tên) |

## 1. `YT_DEMBLOCK` — Đếm block

- Phạm vi: chọn đối tượng; Enter = toàn bộ Model Space. Dịch vụ nhận `Handles` (rỗng = Model Space) hoặc `AllLayouts = true`
  (Model + mọi Paper Space).
- Tên block: dùng **tên hiệu lực** (block động hiện tên gốc, không phải `*U123`). Bỏ block ẩn danh hệ thống (`*X`, `*D`...)
  và block XREF trừ khi `IncludeXrefs`.
- Mỗi block reference → 1 `BlockInstance` (tên, layer, không gian, handle, danh sách thuộc tính TAG = giá trị).
- Nhóm (Core `BlockCounter.Group`, kiểm thử được): luôn theo tên; tùy chọn thêm theo layer và theo **1 thẻ thuộc tính**
  (ví dụ `LOAI`, `DUONGKINH`). Lọc tên theo mẫu ký tự đại diện `*`, `?`, nhiều mẫu ngăn bằng dấu phẩy, không phân biệt hoa thường.
- Form `BlockCountForm`: trên là tùy chọn (lọc tên, nhóm theo layer, nhóm theo thuộc tính — danh sách thẻ lấy từ dữ liệu),
  bảng cập nhật ngay khi đổi tùy chọn, không phải chọn lại đối tượng. Nút Sao chép, Xuất Excel (.xlsx/.csv), Đóng.
  Chân trang: tổng số block, số loại.

## 2. `YT_KHUNGTEN` — Khung tên hàng loạt

- Khung tên = block reference có thuộc tính, tên khớp `TitleBlockNames` trong cài đặt (mặc định rỗng = mọi block có thuộc
  tính). Đọc ở mọi layout giấy và Model; sắp theo thứ tự tab layout (`Layout.TabOrder`), trong Model theo hàng trên → dưới,
  trái → phải.
- Bảng `TitleBlockForm`: mỗi dòng 1 khung tên (cột Không gian, Block, rồi mỗi thẻ thuộc tính 1 cột theo thứ tự trong block).
  Ô sửa được; ô đã sửa tô màu. Chọn block khi bản vẽ có nhiều loại khung tên.
- Công cụ:
  - **Đánh số tờ:** chọn thẻ, mẫu `{0:00}/{1:00}` (số tờ / tổng số tờ), số bắt đầu; áp cho các dòng đang chọn hoặc tất cả.
  - **Điền xuống:** chép giá trị ô đầu tiên trong vùng chọn xuống các ô còn lại cùng cột (ngày, người vẽ, tên dự án...).
  - **Xuất Excel / Nhập Excel:** cột `Handle` là khóa; nhập lại chỉ cập nhật ô có giá trị khác, bỏ qua thẻ lạ và handle không
    có trong bản vẽ (báo số lượng). Đọc .xlsx bằng `XlsxReader` tự viết (không thư viện ngoài) hoặc .csv UTF-8.
  - **Ghi vào bản vẽ:** chỉ ghi các ô thay đổi (`TitleBlockWriteService`), một lần `U` hoàn tác toàn bộ. Báo số thuộc tính đã ghi.
- Thuộc tính khóa (`Constant`) không sửa được: cột chỉ đọc. Thuộc tính nhiều dòng (MText) ghi dạng chuỗi thường.

## 3. `YT_IN_PDF` — In PDF hàng loạt

- Nguồn tờ in:
  - **Layout:** liệt kê mọi layout giấy theo thứ tự tab; dùng thiết lập trang sẵn có của layout, chỉ đổi máy in sang
    máy in PDF trong cài đặt (mặc định `DWG To PDF.pc3`) và giữ khổ giấy nếu máy in PDF có khổ đó, nếu không chọn khổ theo kích
    thước giấy của layout.
  - **Khung tên trong Model:** mỗi block khung tên (tên theo `TitleBlockNames`, hoặc chọn 1 khung mẫu để lấy tên) là 1 tờ.
    Vùng in = khung bao của block. Khổ giấy tự chọn theo kích thước **định nghĩa** block (chưa nhân tỉ lệ): khớp với khổ
    gần nhất trong danh sách khổ của máy in PDF (sai lệch ≤ 5 %, thử cả đơn vị mm và m), xoay giấy theo chiều khung. Không khớp
    → dùng khổ mặc định trong cài đặt, in vừa khổ (Fit). Tỉ lệ in: vừa khổ giấy.
- Mỗi tệp PDF là một lần in riêng (`BeginPlot…EndPlot`); ghi ra tệp tạm `~yt_<tên>.pdf`, in trọn vẹn mới thay tệp đích, nên
  in lỗi không làm mất bản PDF cũ. Tờ lỗi trong tệp gộp → cả tệp gộp không được tạo, bảng kết quả báo từng tờ.
- Tên block khung khi in theo Model lấy từ cài đặt `PlotFrameNames`, trống thì dùng `TitleBlockNames` của YT_KHUNGTEN.
- Thứ tự tờ: Layout theo tab; Model theo hàng (trên → dưới, trái → phải, dung sai hàng = 1/2 chiều cao khung nhỏ nhất), có
  thể kéo lên/xuống trong form.
- Đầu ra: **gộp 1 tệp PDF nhiều trang** (mặc định) hoặc **mỗi tờ 1 tệp**. Thư mục mặc định = thư mục bản vẽ. Mẫu tên tệp:
  `{BanVe}`, `{Layout}`, `{STT}`, `{TT:THE}` (giá trị thuộc tính THE của khung tên). Ký tự không hợp lệ thay bằng `_`,
  trùng tên thêm `_2`, `_3`.
- Nét in (CTB) theo cài đặt (mặc định `monochrome.ctb`). Tạm đặt `BACKGROUNDPLOT = 0` trong lúc in rồi trả lại giá trị cũ.
  Không sửa thiết lập trang của layout (dùng `PlotSettings` tạm, không ghi vào bản vẽ).
- Form `PlotPdfForm`: chọn nguồn, danh sách tờ có ô đánh dấu (khổ giấy dự kiến từng tờ), lên/xuống, chọn hết/bỏ hết; tùy
  chọn đầu ra; nút **In PDF**; thanh trạng thái báo kết quả và mở thư mục sau khi in (tùy chọn).
- Giới hạn đợt 1: khung tên trong Model tính trong WCS, khung nhìn không xoay (DCS = WCS). Không in khung tên nằm trong Paper
  Space theo vùng (dùng chế độ Layout).

## 4. `YT_CAIDAT` — Cài đặt khối CAD

- Tệp `%LOCALAPPDATA%\YFaster\cad.settings.json` (`CadSettings`, đọc/ghi bằng `JsonDto`); hỏng hoặc thiếu → giá trị mặc định.
- Form `CadSettingsForm` dùng `PropertyGrid` có nhóm và mô tả tiếng Việt, nút **Mặc định**, **Lưu**, **Hủy**.
- Mục: Máy in PDF, Nét in (CTB), Khổ mặc định, Thư mục xuất (rỗng = thư mục bản vẽ), Mẫu tên tệp, Gộp 1 tệp, Mở thư mục sau
  khi in, Tên block khung tên (mẫu ký tự đại diện), Mẫu số tờ mặc định.

## Kiểm thử tự động (Core, chạy trên CI)

`BlockCounter` (nhóm, lọc mẫu tên, thẻ thuộc tính thiếu), `TitleBlockTable` (dựng bảng, diff, đánh số tờ, nhập lại theo
handle), `PaperMatcher` (khớp khổ ISO cả 2 chiều, đơn vị m, không khớp), `SheetSorter` (hàng/cột có dung sai),
`FileNamePattern` (thay thế, ký tự cấm, trùng tên), `XlsxReader` (đọc lại tệp do `XlsxWriter` ghi, chuỗi chia sẻ, số, ô trống),
`CadSettings` (JSON khứ hồi), tên lệnh mới qua `CommandNameRules`.

## Ngoài phạm vi đợt 1 (đề xuất đợt 2)

- `YT_BANG` chèn/cập nhật bảng CAD từ Excel: dùng lại `CadTableWriter` của San nền v2 sau khi PR đó được gộp, thêm nút
  "Chèn bảng vào bản vẽ" cho `YT_DEMBLOCK`.
- `YT_LUOITOADO`, `YT_LOP`, `YT_BIENBAO` (P2–P3).

## Bổ sung 16/12/2026 (sau review của Yan)

- **Khung tên XREF, chữ gõ đè lên ô** (cách làm của đơn vị: một layout "dàn" nhiều khung XREF, chữ TEXT/MTEXT đặt vào từng ô):
  lệnh mới `YT_KHUNGTEN_MAU` chọn một khung và chữ mẫu của từng ô, đặt tên cột. Mẫu lưu theo tên khung trong
  `cad.settings.json` (`TextTemplates`), tọa độ theo hệ của khung nên dùng cho mọi khung cùng tên, mọi tỉ lệ.
  `YT_KHUNGTEN` đọc các ô này như thuộc tính (ghép chữ có điểm neo nằm trong ô, gần điểm neo mẫu nhất), ghi lại vào đúng chữ;
  ô trống thì chép chữ cùng ô từ khung khác (giữ kiểu, cỡ, layer, căn lề). Không thấy khung nào → hỏi lập mẫu ngay.
- **YT_IN_PDF "Theo khung tên"**: tìm khung (block hoặc XREF) trong Model **và** các layout, mỗi khung 1 trang
  (in cửa sổ = khung, vừa khổ). Ô chữ của khung dùng được trong mẫu tên tệp `{TT:TEN_O}`.
- **Máy in mạng chậm**: danh sách máy in chỉ hỏi khi mở ô máy in; khổ giấy hỏi đúng máy in PDF, đệm trong phiên;
  đổi máy in trước `RefreshLists` để không chạm máy in của layout.

## Bổ sung 24/12/2026 (sau review độc lập)

- Ghi MTEXT giữ mã định dạng bọc ngoài; chữ có định dạng thay đổi giữa chừng, chữ là field hoặc trên layer khóa thì bỏ qua và báo.
- Vùng dò ô chữ: nới ngang 1,5 và đứng 0,5 lần chiều cao chữ; mỗi chữ chỉ thuộc một ô của một khung.
- Ô trống chỉ được chép chữ mới khi vị trí đó chưa có chữ khác. Thuộc tính và ô chữ ghi trong cùng một giao dịch.
- Mẫu lưu kèm kích thước khung; khung cùng tên khác kích thước (quá 2 %) thì không áp mẫu và cảnh báo.
- Giới hạn: ô có 2 TEXT xếp 2 dòng chỉ đọc/ghi dòng gần điểm neo mẫu nhất; khai báo mỗi dòng thành một cột riêng.
