# Checklist nghiệm thu Cấp nước đợt 1 (Civil 3D 2026)

Lệnh: `YT_CN_THONGKE` (thống kê ống, phụ kiện, thiết bị, khối lượng hào từ Pressure Network). Lệnh chỉ đọc, không sửa bản vẽ.
Đặc tả: `docs/specs/GD3-5-lenh-P1-dac-ta.md`.

**Cài bản thử:** tab Actions → lần chạy `civil3d` mới nhất của nhánh Cấp nước → tải `YFaster-civil3d`, giải nén, đóng Civil 3D, chạy `install.cmd`.

**Chuẩn bị:** bản sao một bản vẽ có ít nhất một Pressure Network, gồm từ 5 ống với ít nhất 2 cỡ DN, có tê, cút, van, trụ cứu hỏa,
một ống cong; mạng đã gán Reference Surface. Thêm một mạng thứ hai chưa gán mặt nếu có.

**Bước 3 và 4 quan trọng nhất:** tài liệu API không nêu cách lấy vật liệu và loại phụ kiện, nên code đọc Part Data theo tên thuộc tính
và chưa được thử trên mạng thật. Không khớp thì gửi lại sheet THUỘC TÍNH GỐC của bước 3 (kiểm tra trước khi gửi vì có thể có tên dự án).

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 1 | Mở tab **YT Civil 3D**, panel **Cấp nước** → **Thống kê cấp nước** | Mở hộp thoại, liệt kê đủ các mạng; vẫn thao tác được trên bản vẽ | | |
| 2 | Bản vẽ không có Pressure Network, gõ `YT_CN_THONGKE` | Báo trên dòng lệnh, không mở hộp thoại | | |
| 3 | Chọn mọi mạng, tích **Kèm bảng thuộc tính gốc** → **Thống kê** → **Xuất Excel...** | Tệp có 4 sheet ỐNG, PHỤ KIỆN, THIẾT BỊ, TỔNG HỢP và thêm THUỘC TÍNH GỐC. Cột Vật liệu có giá trị. Có thanh tiến trình, báo xong, hỏi mở tệp | | |
| 4 | Xem bảng Loại phụ kiện, thiết bị trong hộp thoại | Tê, cút, côn, van, trụ nhận đúng loại. Họ không nhận ra nằm trên cùng, ghi Chưa phân loại | | |
| 5 | Gán loại cho một họ chưa phân loại (hoặc đổi loại một họ) → Thống kê; đóng Civil 3D, mở lại, chạy lại | Họ đó vào đúng loại; lần sau lệnh vẫn nhớ | | |
| 6 | So DN, nút đầu, nút cuối của 3 ống với Pipe Properties | Khớp | | |
| 7 | So chiều dài 3D rồi 2D của 3 ống, gồm một ống cong, với 3D Length và 2D Length Center to Center | Khớp tới 0,01 m; bảng ghi rõ cách đo | | |
| 8 | So Chôn min, Chôn max của 3 ống với Minimum Cover, Maximum Cover | Khớp tới 0,01 m | | |
| 9 | So cỡ và góc của 3 cút, 1 tê thu với Fitting Properties | Cỡ dạng DN110, DN160x110; góc đúng theo catalog | | |
| 10 | So tổng số phụ kiện và thiết bị với Prospector | Khớp, không thiếu cái nào | | |
| 11 | Sheet THIẾT BỊ: so tọa độ một van | X là Bắc, Y là Đông | | |
| 12 | Nhập b, đệm, m; chọn mặt đất; kiểm tra tay V đào của một ống ngắn: (B·H + m·H²) trung bình hai đầu × L, với B = D ngoài + 2b | Sai khác nhỏ | | |
| 13 | Chọn một trong hai mạng | Chỉ thống kê mạng đã chọn | | |
| 14 | Chạy với mạng chưa gán mặt tham chiếu, mặt đất để mặc định | Độ sâu chôn và khối lượng hào để trống, chân bảng tổng hợp có ghi chú số ống bị thiếu | | |
| 15 | Nhấp đúp một dòng ở thẻ Ống và thẻ Thiết bị | Phóng đúng tới giữa ống, tới thiết bị | | |
| 16 | Mở hộp thoại ở bản vẽ A, chuyển sang bản vẽ B rồi bấm Thống kê | Báo hộp thoại đang làm việc với bản vẽ A, không chạy nhầm | | |
| 17 | Chạy lại `YT_TN_THONGKE` trên một mạng cống đã thử | Khối lượng đào không đổi so với bản trước (phần tính hào nay dùng chung) | | |

Ghi lỗi: chụp dòng lệnh và mục cuối trong `%LOCALAPPDATA%\YFaster\journal.log`.
