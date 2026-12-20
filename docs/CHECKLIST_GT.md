# Checklist bộ môn Giao thông — đợt 1 (bản 3, sửa theo góp ý 17/12 lần 2): rải cọc nhiều tuyến, cọc nút giao tự động, xuất bảng tọa độ cọc, bảng yếu tố cong (Civil 3D 2026)

Cài bản mới: tải artifact `YFaster-civil3d` của nhánh Giao thông ở tab Actions, giải nén, đóng Civil 3D, bấm đúp `install.cmd`.
Chuẩn bị: bản vẽ Civil 3D có nhiều tuyến thật (có nút giao, có cung bó vỉa: tuyến Curb Return của Civil 3D hoặc ARC/polyline trên một
layer bó vỉa), mặt tự nhiên, trắc dọc thiết kế.

Bản 2 đã đạt 17/12 (bước 1–17). Bản 3 sửa: rải 17 tuyến chỉ được 5 tuyến; bảng cọc bổ sung phải nhập tay, không xóa được dòng;
thêm cọc nút giao tự động (trả lời câu 5). **Ưu tiên chạy bước 18–26**, các bước cũ chạy lại nếu còn thời gian.

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 1 | Tab **YT Civil 3D**, panel **Giao thông** | Có nút **Rải cọc**, **Xuất bảng tọa độ cọc**, **Bảng yếu tố cong** | | |
| 2 | `YT_GT_COC` | Hộp thoại mở và **vẫn thao tác được bản vẽ** (zoom, pan, chọn đối tượng, gõ lệnh khác) khi hộp thoại đang mở. Bảng tuyến có cột Tình trạng: tuyến chưa rải ghi "Chưa rải" màu cam; tích **Chỉ hiện tuyến chưa rải** chỉ còn các tuyến đó | | |
| 3 | Bấm **Chọn trên màn hình...**, quét chọn 2–3 tuyến trên bản vẽ (lẫn đối tượng khác cũng được), Enter | Các tuyến đó được đánh dấu chọn trong bảng; đối tượng không phải tuyến bị bỏ qua | | |
| 4 | Kiểm tra cột **Trắc dọc TK** và **Nhóm Sample Line** của từng tuyến đã chọn | Trắc dọc gợi ý đúng trắc dọc thiết kế (tên có TK/FG, hoặc trắc dọc đã dùng lần rải trước); nhóm mặc định `<tuyến> - Cọc`. Sửa được từng dòng | | |
| 5 | Thêm cọc bổ sung: cột **Tuyến** chọn 1 tuyến, tên `Cống C1`, lý trình `Km0+515.5`. Chọn style, **Nhãn** = một label style; bấm **Rải cọc N tuyến** | Thanh tiến trình chạy theo từng tuyến; xong hộp thoại vẫn mở, dòng trạng thái ghi số tuyến/cọc/Sample Line; cột Tình trạng các tuyến vừa rải đổi thành "Đã rải … cọc". Cống C1 chỉ có ở đúng tuyến đã chọn | | |
| 6 | Prospector → từng tuyến → Sample Line Groups | Mỗi tuyến một nhóm, mỗi cọc một Sample Line, đúng style và label style đã chọn | | |
| 7 | **Lỗi 17/12**: chọn lại 1 tuyến đã rải, đổi **Nhãn** sang label style khác (và đổi style Sample Line), bấm **Rải cọc** | Hộp thoại hỏi xác nhận rải lại; đồng ý → nhãn và style trên bản vẽ đổi sang style mới. Không có nhãn bị nhân đôi (ghi lại nếu thấy 2 lớp nhãn) | | |
| 8 | Rải lại tuyến đó với **Nhãn** = `(giữ nhãn đang có)` | Nhãn giữ nguyên style hiện tại. Chọn `(xóa nhãn của nhóm)` → nhãn của nhóm bị xóa | | |
| 9 | Một Sample Line tự vẽ thêm trong nhóm, rồi rải lại tuyến | Sample Line tự vẽ vẫn còn; Sample Line YFaster được tạo lại | | |
| 10 | `U` sau một lần rải nhiều tuyến | Một lần U hoàn tác cả lần rải đó | | |
| 11 | Khi hộp thoại rải cọc đang mở, mở bản vẽ khác và gọi `YT_GT_COC` | Hộp thoại cũ đóng, hộp thoại mới hiện danh sách tuyến của bản vẽ đang mở | | |
| 12 | Dời 1 Sample Line cọc (grip) sang lý trình khác, đổi tên 1 Sample Line, tự thêm 1 Sample Line trong nhóm. Gọi `YT_GT_BANGCOC` | Hộp thoại **Xuất bảng tọa độ cọc** mở, không khóa bản vẽ, tự chọn sẵn các tuyến đã rải; có thể chọn tuyến nút giao (tuyến curb return) | | |
| 13 | Chọn tệp Excel, bấm **Xuất Excel** | Thanh tiến trình; xong có thông báo hoàn thành và hỏi **Mở tệp ngay?** → Có mở đúng tệp | | |
| 14 | Kiểm tra tệp Excel | Sheet **TONG HOP** (mỗi tuyến 1 dòng, dòng TỔNG) + mỗi tuyến 1 sheet. Cọc đã dời ghi lý trình/tọa độ mới; cọc đổi tên ghi tên mới; Sample Line thêm tay có ghi chú "Sample Line thêm tay"; STT, khoảng cách lẻ/cộng dồn tính lại theo thứ tự lý trình; cao độ TN/TK, Đào/Đắp đúng | | |
| 15 | Tệp Excel đang mở trong Excel, xuất lại cùng tên | Báo không ghi được tệp, Civil 3D không treo | | |
| 16 | `YT_GT_CONG` → Enter | Bảng yếu tố cong hiện **không khóa bản vẽ** | | |
| 17 | `YT_DANHMUC` | `catalog.json` có `YT_GT_COC`, `YT_GT_BANGCOC`, `YT_GT_CONG` | | |
| 18 | **Lỗi 17/12 lần 2** (nguyên nhân: Civil 3D không cho trùng tên Sample Line trong cả bản vẽ): `YT_GT_COC`, **Chọn tất cả** (17 tuyến), để đánh dấu **Tên Sample Line = "<tuyến> - <cọc>"**, bấm **Rải cọc 17 tuyến** | Sample Line tên `RD_A4 - Km0`, `RD_A4 - C1`...; bảng tọa độ (YT_GT_BANGCOC) vẫn ghi tên cọc `Km0`, `C1`. Xong hiện bảng **Kết quả rải cọc**: mỗi tuyến một dòng (Đạt / Thiếu cọc / Không tạo được / Bỏ qua), số cọc, số Sample Line đã tạo, số lỗi, ghi chú. Mong đợi cả 17 tuyến **Đạt** | | |
| 19 | Nếu còn tuyến không Đạt: bấm **Mở tệp nhật ký** trong bảng kết quả | Mở `%LOCALAPPDATA%\YFaster\YT_GT_COC.log` có lỗi Civil 3D từng cọc. **Gửi tệp này vào thread** (đây là dữ liệu để sửa tận gốc) | | |
| 20 | Prospector: kiểm tra vài tuyến trước đây không rải được | Có nhóm Sample Line và đủ cọc | | |
| 21 | Khung **Cọc bổ sung, cọc nút giao**: đánh dấu **Giao tim tuyến**, bấm **Tìm cọc nút giao** | Bảng hiện cọc `NG1, NG2...` trên các tuyến đã chọn, ghi chú "giao <tuyến kia>"; lý trình đúng điểm giao tim (cả nút chữ T: tuyến nhánh bắt đầu trên tim tuyến chính) | | |
| 22 | Đánh dấu **Đầu/cuối bó vỉa**, chọn **layer** bó vỉa (hoặc để "(chỉ Curb Return Civil 3D)" nếu nút dựng bằng Intersection), **cách tim ≤** 30 m, bấm **Tìm cọc nút giao** | Thêm cọc `BV1, BV2...`: mỗi cung bó vỉa cho 2 cọc, mỗi cọc trên một tuyến, tại chân vuông góc từ tiếp điểm bó vỉa về tim tuyến; ghi chú bó vỉa trái/phải. Cung đường cong trên cùng một tuyến không sinh cọc | | |
| 23 | Chọn 1–2 dòng (bấm ô xám đầu dòng, giữ Ctrl để chọn nhiều), bấm **Xóa dòng chọn** (hoặc phím Delete); thử **Xóa hết** | Dòng bị xóa. Sửa được tên, lý trình của dòng còn lại | | |
| 24 | Bấm **Lấy điểm trên màn hình...**, bấm 2 điểm gần tuyến, Enter | Thêm 2 dòng `BS…` trên tuyến gần nhất, lý trình = chân vuông góc (ghi chú độ lệch). Sửa tên trong bảng | | |
| 25 | Bấm **Rải cọc** | Sample Line NG/BV/BS có trên bản vẽ đúng lý trình; cọc trùng lý trình cọc chi tiết thì lấy tên NG/BV; ở đầu tuyến nhánh nút chữ T giữ tên "Đầu tuyến", NG vào ghi chú | | |
| 26 | Đánh dấu **Giao tim tuyến** nhưng **không** bấm Tìm, bấm **Rải cọc** | Lệnh tự tìm cọc nút giao khi rải (giống bước 21, không xem trước) | | |
| 27 | Mở **YT_GT_COC** và **YT_GT_BANGCOC** trên máy đặt Windows phóng to 125–150% (hoặc Settings > Accessibility > Text size lớn hơn) | Không chữ nào đè lên ô nhập; nút hiện đủ chữ; hộp thoại không cao quá màn hình: phần giữa cuộn, hàng nút Rải cọc/Đóng luôn hiện ở đáy (lỗi 20/12) | | |

## Câu hỏi cho bộ môn (trả lời vào thread)

1. Tên cọc chi tiết: giữ `C1, C2...`, đổi thành chỉ số `1, 2...`, hay đánh số liên tục cả cọc chính?
2. Có bỏ cọc chi tiết quá gần cọc chính (ví dụ cách P1 0,28 m) không? Nếu có, khoảng cách tối thiểu bao nhiêu?
3. Bảng yếu tố cong cần thêm cột nào: độ mở rộng, siêu cao, chiều dài đoạn chêm, phương vị cạnh?
4. Bề rộng Sample Line mặc định bao nhiêu, và style/label style nào trong template đơn vị dùng cho cọc?
5. ~~Cọc nút giao~~ Đã trả lời 17/12: tự phát sinh cọc tại giao tim tuyến và đầu/cuối bó vỉa (bước 21–26).
6. ~~Tên cọc nút giao~~ Đã chốt 17/12: giữ `NG1, NG2...`, `BV1, BV2...` theo từng tuyến. Sửa tên cọc hàng loạt làm ở giai đoạn sau.
7. Cung bó vỉa trong bản vẽ đơn vị thường vẽ bằng gì: Intersection của Civil 3D (Curb Return), ARC, hay polyline có cung? Trên layer nào?

Ghi lỗi: chụp dòng lệnh + `%LOCALAPPDATA%\YFaster\journal.log` và `%LOCALAPPDATA%\YFaster\YT_GT_COC.log`, gửi vào thread.
