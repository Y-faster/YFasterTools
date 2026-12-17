# Checklist bộ môn Giao thông — đợt 1 (bản 2, sửa theo góp ý 17/12): rải cọc nhiều tuyến, xuất bảng tọa độ cọc, bảng yếu tố cong (Civil 3D 2026)

Cài bản mới: tải artifact `YFaster-civil3d` của nhánh Giao thông ở tab Actions, giải nén, đóng Civil 3D, bấm đúp `install.cmd`.
Chuẩn bị: 1 bản vẽ Civil 3D có tuyến thật (có ít nhất 1 đường cong có chuyển tiếp và 1 đường cong tròn đơn), mặt tự nhiên,
trắc dọc thiết kế; bảng yếu tố cong và bảng tọa độ cọc làmBản này đã chạy đạt các bước của bản 1 (16–17/12). Bản 2 thêm: chọn tuyến trên màn hình, rải nhiều tuyến một lần, sửa lỗi label style
khi rải lại, tách xuất bảng tọa độ thành lệnh **Xuất bảng tọa độ cọc** (`YT_GT_BANGCOC`), hộp thoại không khóa bản vẽ, xuất Excel có
thanh tiến trình và hỏi mở tệp. Chỉ cần chạy lại các bước dưới.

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

` có `YT_GT_COC`, `YT_GT_CONG` với schema đầu vào/đầu ra | | |

## Câu hỏi cho bộ môn (trả lời vào thread)

1. Tên cọc chi tiết: giữ `C1, C2...`, đổi thành chỉ số `1, 2...`, hay đánh số liên tục cả cọc chính?
2. Có bỏ cọc chi tiết quá gần cọc chính (ví dụ cách P1 0,28 m) không? Nếu có, khoảng cách tối thiểu bao nhiêu?
3. Bảng yếu tố cong cần thêm cột nào: độ mở rộng, siêu cao, chiều dài đoạn chêm, phương vị cạnh?
4. Bề rộng Sample Line mặc định bao nhiêu, và style/label style nào trong template đơn vị dùng cho cọc?
5. Bảng tọa độ cọc nút giao: chỉ cần cọc trên các tuyến curb return như tuyến thường, hay cần thêm cọc riêng của nút (tâm nút, điểm đầu/cuối bó vỉa)?

Ghi lỗi: chụp dòng lệnh + nội dung `%LOCALAPPDATA%\YFaster\journal.log` (mục cuối), gửi vào thread.
