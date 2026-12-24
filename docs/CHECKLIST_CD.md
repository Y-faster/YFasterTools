# Checklist nghiệm thu Cấp điện đợt 1 (Civil 3D 2026)

Lệnh: `YT_CD_COT` (rải cột theo tuyến), `YT_CD_CAP` (chiều dài cáp), `YT_CD_GANCAP` (gán loại cáp, dùng chung hộp thoại với `YT_CD_CAP`), `YT_CD_THONGKE` (thống kê thiết bị).
Đặc tả: `docs/specs/GD3-5-lenh-P1-dac-ta.md`.

**Chưa thử trên phần mềm thật:** phần tính toán có test tự động; phần đọc, ghi bản vẽ mới chỉ biên dịch với Civil 3D 2026 và chưa chạy trên bản vẽ nào.

**Cài bản thử:** tab Actions → lần chạy `civil3d` mới nhất của nhánh Cấp điện → tải `YFaster-civil3d`, giải nén, đóng Civil 3D, chạy `install.cmd`.

**Chuẩn bị:** bản sao một bản vẽ có ít nhất 2 Alignment giao nhau, một tuyến có đường cong; một block cột đèn có thuộc tính (ví dụ chiều cao, công suất), một block tủ điện.

**Bước 2, 5, 6 và 9 quan trọng nhất:** đây là các bước ghi bản vẽ và dễ mất công chỉnh tay nhất nếu sai.

## YT_CD_COT

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 1 | Mở tab **YT Civil 3D**, panel **Cấp điện** → rải cột. Bấm **Xem trước** | Hộp thoại không khóa bản vẽ. Có bảng cột, bản vẽ không đổi | | |
| 1a | Bấm **Chọn tuyến trên mặt bằng**, quét vài tuyến lẫn đối tượng khác, Enter; thử lại rồi nhấn Esc | Các tuyến tim vừa chọn được tích thêm; tuyến mép đường, bó vỉa và đối tượng khác bị bỏ qua, có dòng báo số tuyến. Esc thì danh sách không đổi | | |
| 2 | Tuyến thẳng, bên trái, cách tim 8 m, bước 30 m → **Rải cột**, rồi `U` một lần | Cột nằm bên trái theo chiều lý trình tăng, tên dạng N1-T01. Bảng ghi chiều dài đoạn lẻ cuối. Một lần `U` xóa hết cột vừa rải | | |
| 3 | Hai bên đối xứng, hai bên so le, dải phân cách; sau đó Chia đều | Trái T01, T02; phải P01, P02 đánh số riêng; giữa dùng G. Chia đều thì không còn đoạn lẻ, bước không vượt số nhập | | |
| 4 | Tuyến có đường cong: đo khoảng cách hai cột liền nhau dọc hàng cột; nhập thêm bước riêng trong cong | Khớp cột khoảng cách trong bảng | | |
| 5 | Tích **Ngắt tại nút giao**, nhập khoảng ngắt | Không có cột trong khoảng ngắt mỗi phía của nút, đo dọc tim tuyến từ điểm giao hai tim. Sau mỗi nút, bước cột tính lại từ đầu. Dòng ghi chú dưới bảng liệt kê lý trình các nút đã ngắt | | |
| 6 | Dùng block của đơn vị có thuộc tính riêng (thử cả thuộc tính nhiều dòng nếu có) | Tên cột, tuyến, lý trình được điền; các thuộc tính khác giữ giá trị mặc định, đúng định dạng | | |
| 7 | **Thêm cột...**, chọn điểm ở góc nút, rồi **Rải cột** lại | Cột thêm tay còn nguyên, số thứ tự theo lý trình | | |
| 8 | Dời một cột 3 m → **Cập nhật theo tuyến** lần lượt với 3 lựa chọn **Cột đã dời tay** (`U` giữa các lần) | Giữ nguyên: có trong danh sách để quyết định. Nhận vị trí mới: lý trình, cách tim ghi theo chỗ mới. Đưa về tuyến: về chỗ cũ | | |
| 9 | Sau khi **Nhận vị trí mới**, **Rải cột** lại hai lần | Cột đã nhận còn nguyên, không có cột mới sát bên, không trùng tên | | |
| 10 | Copy một cột sang chỗ khác → **Rải cột** lại **hai lần** | Bản sao được giữ, có ghi chú, không bị đánh số, không làm thiếu cột trên hàng | | |
| 10a | Copy một cột → **Cập nhật** với **Nhận vị trí mới** → **Rải cột** lại | Bản sao thành cột riêng, có tên mới; cột chuẩn bên cạnh vẫn còn | | |
| 10b | Copy một cột **tại chỗ** (hai block chồng nhau) → **Rải cột** lại | Còn đúng một cột tại đó, có ghi chú đã xóa block chồng | | |
| 10c | Dời cột cuối của đoạn 0–90 m thêm 5 m → rải lại chỉ đoạn đó (sửa ô Đến lý trình) | Không có cột mới sát cột đã dời; cột ngoài đoạn còn nguyên | | |
| 11 | Dời hoặc sửa đỉnh Alignment → **Cập nhật theo tuyến** | Cột về đúng lý trình và cách tim; chữ thuộc tính đi theo cột | | |
| 12 | Rải thêm hàng thứ hai cùng bên, cách tim khác, bỏ chọn **Xóa cột cũ** | Cả hai hàng còn đủ | | |
| 13 | Khóa layer của cột rồi rải lại | Báo tên layer bị khóa, không ghi gì vào bản vẽ | | |
| 14 | Xuất bảng tọa độ ra Excel | Có thanh tiến trình, báo xong, hỏi mở tệp. X là Bắc, Y là Đông | | |

## YT_CD_CAP

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 15 | **Khai báo thiết bị...**: gán nhóm cho block cột, tủ; Lưu; Xuất Excel, sửa, Nhập Excel; đóng và mở lại Civil 3D | Khai báo còn nguyên, dùng chung cho cả 3 lệnh | | |
| 16 | Vẽ polyline qua các cột, gán loại cáp theo layer; bấm **Tính** khi dự phòng còn 0 | Hiện cảnh báo với **Nhập dự phòng** và **Tiếp tục với 0** | | |
| 17 | Cáp 100 m từ cột tới cột, qua 1 cột giữa, k = 0, a = 2 m | 108,0 m | | |
| 18 | **Chọn đường và gán** cho một polyline, tính lại; rồi **Xóa loại gán riêng** | Loại gán riêng được ưu tiên hơn loại của layer; `U` hoàn tác được | | |
| 19 | Kéo một đầu cáp ra xa cột; vẽ chồng khít hai đường cùng loại | Báo đầu cáp hở; đường chồng khít bị loại khỏi tổng và có trong danh sách riêng | | |
| 20 | Khai một layer là hào | Có bảng chiều dài hào, không cộng vào cáp | | |

## YT_CD_THONGKE

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 21 | Khai báo móng, tiếp địa, số đèn, công suất cho block cột; thống kê cả bản vẽ | Số cột khớp số block trong bản vẽ; móng, đèn, tổng công suất đúng theo số cột | | |
| 22 | Để một block chưa khai báo nhóm | Có trong danh sách chưa khai báo, không bị bỏ âm thầm | | |
| 23 | Chọn một phần bản vẽ; tích kèm bảng cáp; xuất Excel | Chỉ đếm block đã chọn, có ghi chú bảng cáp tính trên cả bản vẽ | | |
| 24 | Mở hộp thoại ở bản vẽ A, chuyển sang bản vẽ B rồi bấm chạy | Báo hộp thoại đang làm việc với bản vẽ A, không chạy nhầm | | |
| 24a | Mở cả bốn hộp thoại Cấp điện ở giao diện tối và sáng (`COLORTHEME` 0 và 1), đóng rồi mở lại vài lần | Cùng kiểu với các hộp thoại khác, chữ không bị cắt, cửa sổ không rộng dần | | |
| 25 | Chạy `YT_CD_CAP`, `YT_CD_THONGKE` trên AutoCAD thuần (nếu có máy cài) | Chạy được bằng cách gõ tên lệnh | | |

## Đã thử bản trước (lần build 51537658076)?

Bản mới gộp giao diện chung và sửa thêm phần rải lại cột. Chỉ cần thử lại các bước **1, 8, 9, 10, 10a, 10b, 10c, 12, 14, 15, 16, 23, 24, 24a**. Kết quả các bước còn lại vẫn dùng được, vì phần tính toán không đổi.

Đã thử bước 1–4 của bản 51547066805 thì với bản mới chỉ cần thêm **1a, 5**, rồi làm tiếp từ bước **6**.

## Giới hạn cần biết

- Muốn dời cột thì dùng lệnh Move. Cắt rồi dán sang chỗ khác tạo ra block mới nên lệnh coi là bản sao, và rải lại sẽ đặt thêm cột ở chỗ cũ.
- Dời một cột quá nửa bước thì khi rải lại nó thay cho vị trí chuẩn gần nhất, có thể là cột kế bên. Xem cột khoảng cách trong bảng để phát hiện chỗ vượt bước.

- Ngắt nút giao chỉ xét tim giao tim của các Alignment loại Centerline và Rail (cắt nhau, hoặc đầu tuyến cách tim kia không quá 1 m). Đường vẽ bằng polyline không được xét. Khoảng ngắt là một số chung cho mọi nút, không tự lấy theo bó vỉa hay góc giao. Cột thêm tay, cột dời tay nằm trong khoảng ngắt vẫn được giữ.
- Lệnh không tính độ rọi, sụt áp và không kết luận bước cột đạt chuẩn.
- Cáp khác loại vẽ chồng khít vẫn được cộng đủ, có ghi chú. Hai đường chỉ chồng nhau **một phần** thì không phát hiện được.
- Hai cột, tủ cách nhau từ 0,1 m trở xuống được coi là chèn trùng chỗ và chỉ tính một lần.
- Hệ số k và chiều dài a không được nhớ sang phiên làm việc sau, để không dùng nhầm số của dự án khác.

Ghi lỗi: chụp dòng lệnh và mục cuối trong `%LOCALAPPDATA%\YFaster\journal.log`.
