# Checklist nghiệm thu khối CAD đợt 1 (bộ môn trình bày / in ấn)

Lệnh: `YT_DEMBLOCK`, `YT_KHUNGTEN`, `YT_KHUNGTEN_MAU`, `YT_IN_PDF`, `YT_CAIDAT` (tab **YT CAD**). Thử trên **Civil 3D 2026** và nếu có,
trên **AutoCAD thuần** (lệnh CAD phải chạy được cả hai).

Cài bản mới: tải artifact `YFaster-civil3d` của nhánh PR này ở tab Actions, giải nén, đóng AutoCAD/Civil 3D, bấm đúp `install.cmd`.

Chuẩn bị (dùng bản sao, không dùng bản vẽ đang phát hành):
- Bản vẽ A: 5–10 layout giấy có block khung tên có thuộc tính (ATT), ít nhất 1 layout A1, còn lại A3; 1 layout đang
  cài máy in khác (không phải DWG To PDF).
- Bản vẽ B: Model có 4–6 block khung tên đặt thành lưới (2 hàng), 1 khung A1 và 1 khung xoay 90°.
- Bản vẽ C: Model có block đèn/trụ/hố ga có thuộc tính (vd CONGSUAT), có block động, có xref.

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 1 | Mở bản vẽ, tab **YT CAD** | Panel Thống kê có "Đếm block", In ấn có "In PDF hàng loạt" và "Khung tên hàng loạt", Hệ thống có "Cài đặt" | | |
| **Đếm block** | | | | |
| 2 | Bản vẽ C: `YT_DEMBLOCK` → Enter (toàn bộ Model) | Bảng tên block + số lượng; block động gộp theo tên gốc; block xref, block ẩn danh không bị đếm | | |
| 3 | Tick "Nhóm theo layer", chọn "Nhóm theo thuộc tính" = CONGSUAT | Bảng tách theo layer và giá trị CONGSUAT; block không có thuộc tính hiện "(không có)"; dòng tổng không đổi | | |
| 4 | Gõ `DEN*` vào ô lọc | Chỉ còn block bắt đầu bằng DEN; chữ hoa/thường như nhau | | |
| 5 | Chọn trước vài block rồi gọi lệnh; gọi lại với tùy chọn TatCaLayout | Chỉ đếm block đã chọn / đếm cả Model và mọi layout | | |
| 6 | **Sao chép (Excel)** rồi dán vào Excel; **Xuất Excel...** | Dán đúng cột; tệp .xlsx mở được, tiếng Việt đúng, có dòng TỔNG CỘNG | | |
| **Khung tên hàng loạt** | | | | |
| 7 | Bản vẽ A: `YT_KHUNGTEN` | Bảng mỗi khung tên 1 dòng, xếp theo thứ tự tab layout; cột = các thẻ ATT; thẻ hằng (constant) tô xám, không sửa được | | |
| 8 | Sửa vài ô | Ô sửa đổi màu; đóng bảng khi chưa ghi → hỏi xác nhận | | |
| 9 | Đánh số: chọn thẻ số bản vẽ, mẫu `{0:00}/{1:00}`, bắt đầu 1 → **Đánh số** (chọn 3 dòng rồi đánh số lại) | Chuỗi 01/10 ... 10/10; khi chỉ chọn 3 dòng, tổng vẫn là số tờ của cả bộ | | |
| 10 | Chọn 1 ô có giá trị → **Điền xuống** | Các dòng đang chọn bên dưới nhận cùng giá trị | | |
| 11 | **Xuất Excel...**, sửa trong Excel (gõ ngày/số dạng văn bản), **Nhập Excel...** | Dữ liệu khớp theo cột Handle; dòng không khớp được báo; ngày không bị đổi định dạng | | |
| 12 | **Ghi vào bản vẽ** | Thuộc tính trên khung tên đổi đúng; căn lề chữ giữ nguyên; thuộc tính nhiều dòng (MText) giữ xuống dòng | | |
| 13 | Khóa layer của 1 khung tên, sửa ô của khung đó rồi ghi | Khung đó bị bỏ qua và được báo; ô vẫn giữ màu "đã sửa" | | |
| 14 | Đóng bảng, gõ `U` | Toàn bộ thay đổi ở bước 12 hoàn tác bằng 1 lần U | | |
| **In PDF hàng loạt** | | | | |
| 15 | Bản vẽ A: `YT_IN_PDF`, nguồn "Layout giấy", mặc định gộp 1 tệp → **In PDF** | 1 tệp `<tên bản vẽ>.pdf`, đúng thứ tự tab, đúng khổ (A3 ngang, trang A1 là A1); nét in monochrome; thư mục tự mở | | |
| 16 | Layout cài máy in khác (bước chuẩn bị) | Cột "Ghi chú" báo khổ được thay; trang in ra đúng khổ, **không bị xoay ngang/dọc sai** | | |
| 17 | Bỏ "Gộp thành 1 tệp", mẫu tên `{STT}_{Layout}` | Mỗi layout 1 tệp, tên 01_..., 02_...; ký tự cấm trong tên được thay | | |
| 18 | Dùng Lên/Xuống, bỏ tick 2 tờ, in lại | PDF theo thứ tự mới, thiếu đúng 2 tờ đã bỏ | | |
| 19 | Bản vẽ B: nguồn "Theo khung tên", **Chọn khung mẫu...** chọn 1 khung, thứ tự "Theo hàng" | Danh sách đủ khung, xếp trên → dưới, trái → phải; khung A1 nhận khổ A1, khung xoay nhận đúng hướng | | |
| 20 | In bước 19 | Mỗi khung 1 trang, nội dung nằm giữa, vừa khổ (Fit), không bị cắt mép | | |
| 21 | Mở sẵn tệp PDF đích trong trình xem PDF rồi in lại | Báo lỗi rõ "tệp đang mở" cho tờ đó, các tờ/tệp khác vẫn in; không treo AutoCAD | | |
| 22 | Bấm Hủy trên hộp tiến độ khi đang in | Dừng các tờ còn lại; không để lại tệp `~yt_*.pdf` tạm | | |
| 23 | Sau khi in, kiểm tra layout hiện hành và cài đặt in của các layout | Layout hiện hành trở về như trước; cài đặt trang (Page Setup) của layout **không bị thay đổi** | | |
| **Khung tên XREF, chữ gõ đè lên ô (bản vẽ "dàn" nhiều khung trên một layout)** | | | | |
| 27 | Bản vẽ D (khung tên là XREF, chữ TEXT/MTEXT gõ vào ô): `YT_KHUNGTEN` | Báo không thấy khung có thuộc tính, hỏi "lập mẫu ô chữ ngay?" → Enter | | |
| 28 | Chọn khung XREF trên một layout, lần lượt chọn chữ tên bản vẽ, số hiệu, số tờ, đặt tên cột (TEN_BAN_VE, SO_HIEU, SO_TO), Enter | Dòng lệnh báo đã lưu mẫu 3 ô; bảng khung tên mở ra, mỗi khung (kể cả nhiều khung trên cùng layout) 1 dòng, đúng thứ tự trái → phải, đúng chữ từng ô | | |
| 29 | Sửa vài ô, đánh số tờ cột SO_TO, **Ghi vào bản vẽ** | Chữ trên bản vẽ đổi đúng ô, giữ kiểu chữ, cỡ chữ, căn lề | | |
| 30 | Xóa chữ số tờ ở một khung, chạy lại `YT_KHUNGTEN`, nhập số tờ cho khung đó, ghi | Chữ mới được tạo đúng ô, cùng kiểu với khung khác | | |
| 31 | `YT_KHUNGTEN_MAU` chọn lại khung → Them, thêm 1 ô | Mẫu có thêm cột mới, các cột cũ giữ nguyên | | |
| 32 | `YT_IN_PDF` nguồn "Theo khung tên", **Chọn khung mẫu...** chọn khung XREF, mẫu tên `{TT:SO_HIEU}`, bỏ gộp | Mỗi khung (kể cả nhiều khung trên 1 layout) ra 1 trang đúng khổ; tên tệp lấy theo chữ ô SO_HIEU | | |
| 33 | Trên bản sao: khung có MTEXT đổi font/màu cho cả chữ, sửa bằng `YT_KHUNGTEN` rồi Ghi; thử thêm MTEXT chỉ tô màu một phần chữ | Chữ thứ nhất đổi nội dung, giữ font và màu. Chữ thứ hai bị bỏ qua kèm lý do "nhiều định dạng", không đổi gì | | |
| 34 | Kéo chữ số hiệu của một khung lệch hẳn khỏi vị trí mẫu, chạy `YT_KHUNGTEN`, điền ô trống đó rồi Ghi | Không sinh chữ chồng lên chữ cũ; ô bị bỏ qua kèm lý do, hoặc chữ mới nằm chỗ trống không đè | | |
| 35 | Số tờ là field: sửa và Ghi | Bị bỏ qua kèm lý do "chữ là field" | | |
| 36 | `YT_CAIDAT` → **Mặc định** → **Lưu**, chạy lại `YT_KHUNGTEN` | Mẫu ô chữ vẫn còn | | |
| **Cài đặt** | | | | |
| 24 | `YT_CAIDAT`: đổi khổ mặc định A1, nét in, mẫu tên tệp, tên block khung → **Lưu**; gọi lại `YT_IN_PDF` | Giá trị mới được dùng; **Mặc định** đưa về như cũ | | |
| 25 | `YT_DANHMUC` | `catalog.json` có 5 lệnh mới kèm schema đầu vào/đầu ra | | |
| 26 | Lặp nhanh bước 2, 7, 15 trên AutoCAD thuần (nếu có máy) | Chạy giống Civil 3D | | |

Ghi lỗi: chụp màn hình + dòng lệnh + mục cuối của `%LOCALAPPDATA%\YFaster\journal.log`, gửi vào thread.
Tệp cài đặt CAD: `%LOCALAPPDATA%\YFaster\cad.settings.json` (xóa tệp này để về mặc định).
