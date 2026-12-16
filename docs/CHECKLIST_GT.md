# Checklist bộ môn Giao thông — đợt 1: rải cọc, bảng yếu tố cong (Civil 3D 2026)

Cài bản mới: tải artifact `YFaster-civil3d` của nhánh Giao thông ở tab Actions, giải nén, đóng Civil 3D, bấm đúp `install.cmd`.
Chuẩn bị: 1 bản vẽ Civil 3D có tuyến thật (có ít nhất 1 đường cong có chuyển tiếp và 1 đường cong tròn đơn), mặt tự nhiên,
trắc dọc thiết kế; bảng yếu tố cong và bảng tọa độ cọc làm bằng cách cũ (Civil 3D report hoặc phần mềm đang dùng) để so.

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 1 | Mở Civil 3D, tab **YT Civil 3D**, panel **Giao thông** | Có thêm 2 nút **Rải cọc** và **Bảng yếu tố cong** cạnh **Danh sách tuyến** | | |
| 2 | `YT_GT_CONG` → chọn tuyến | Bảng mỗi đỉnh 1 dòng: Rẽ, α (độ-phút-giây), R, Lct đầu/cuối, T, P, K, lý trình TĐ/P/TC/đỉnh, tọa độ đỉnh | | |
| 3 | So bảng bước 2 với bảng làm bằng cách cũ | α lệch ≤ 1"; R đúng; T, P, K, lý trình, tọa độ đỉnh lệch ≤ 1 cm. Ghi lại đỉnh nào lệch | | |
| 4 | `YT_GT_CONG` → Enter (mọi tuyến) → **Xuất Excel...** | Mỗi tuyến 1 sheet "BẢNG YẾU TỐ CONG: tên tuyến", tiếng Việt đúng, số dạng số | | |
| 5 | Chọn sẵn tuyến rồi gõ `YT_GT_COC` | Hộp thoại **Rải cọc tuyến** mở, ô Tuyến đã chọn đúng tuyến | | |
| 6 | Chọn trắc dọc TK và mặt TN, cọc chi tiết 20 m, trong cong 10 m, thêm cọc bổ sung `Cống C1` lý trình `Km0+515.5`; phần Sample Line: nhóm mới (tên gợi ý), chọn style và label style của template, bề rộng 20/20 m; bấm **Rải cọc** | Bảng tọa độ cọc: Km0, H1..H9, Km1..., TĐ/NĐ/P/NC/TC đúng số đỉnh, C1, C2... đánh số liên tục; cọc Cống C1 đúng lý trình | | |
| 7 | Kiểm tra cột khoảng cách lẻ, cộng dồn, X (Bắc), Y (Đông) | So 5 cọc với bảng cũ / lệnh ID: lệch ≤ 1 mm | | |
| 8 | Kiểm tra cột cao độ TN, TK, Đào/Đắp | So 5 cọc với trắc dọc Civil 3D (nhãn cao độ): khớp ≤ 1 cm; đào âm, đắp dương | | |
| 9 | Prospector → tuyến → Sample Line Groups | Có nhóm mới, mỗi cọc một Sample Line tên = tên cọc (H lặp ghi `H1 (Km1)`), đúng style/label style đã chọn, nằm vuông góc tuyến, rộng 20 m mỗi bên. Không có text/line rời. Sửa tuyến (kéo grip) → Sample Line đi theo | | |
| 10 | Tự tạo thêm 1 Sample Line bằng lệnh Civil 3D trong nhóm; chạy lại `YT_GT_COC` cùng nhóm, khoảng cách 25 m | Sample Line YFaster cũ bị thay, Sample Line tự tạo vẫn còn; nhóm/tuyến khác không đổi. Tạo Section View từ nhóm được ngay (mặt TN đã được lấy mẫu) | | |
| 11 | `U` | Một lần U hoàn tác toàn bộ lần rải cọc vừa rồi | | |
| 12 | Bảng tọa độ cọc → **Xuất Excel...** | Sheet "BẢNG TỌA ĐỘ CỌC: tên tuyến", cột số đúng định dạng, cột Đào/Đắp có dấu +/− | | |
| 13 | Tuyến có phương trình lý trình (nếu có) | Dòng lệnh cảnh báo "phương trình lý trình" | | |
| 14 | `YT_DANHMUC` | `catalog.json` có `YT_GT_COC`, `YT_GT_CONG` với schema đầu vào/đầu ra | | |

## Câu hỏi cho bộ môn (trả lời vào thread)

1. Tên cọc chi tiết: giữ `C1, C2...`, đổi thành chỉ số `1, 2...`, hay đánh số liên tục cả cọc chính?
2. Có bỏ cọc chi tiết quá gần cọc chính (ví dụ cách P1 0,28 m) không? Nếu có, khoảng cách tối thiểu bao nhiêu?
3. Bảng yếu tố cong cần thêm cột nào: độ mở rộng, siêu cao, chiều dài đoạn chêm, phương vị cạnh?
4. Bề rộng Sample Line mặc định bao nhiêu, và style/label style nào trong template đơn vị dùng cho cọc?

Ghi lỗi: chụp dòng lệnh + nội dung `%LOCALAPPDATA%\YFaster\journal.log` (mục cuối), gửi vào thread.
