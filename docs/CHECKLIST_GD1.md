# Checklist nghiệm thu GĐ1 (Civil 3D 2026; 2025 thử sau trên máy khác)

Cài bản mới: tải artifact `YFaster-civil3d` của nhánh GĐ1 ở tab Actions, giải nén, đóng Civil 3D, bấm đúp `install.cmd`.
Chuẩn bị: 1 tệp điểm đo thật (TXT/CSV), 1 bản vẽ Civil 3D có polyline ranh giới san nền, biết trước khối lượng tính bằng cách
cũ (Volume Surface Civil 3D hoặc bảng tay) để so.

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 1 | Mở Civil 3D, tab **YT Civil 3D** | Có panel **Khảo sát** (4 nút) và **San nền** (2 nút); tab **YT CAD** panel Thống kê có thêm "Tổng diện tích" | | |
| 2 | `YT_KS_SOATDIEM` → Tệp → chọn tệp điểm | Dòng lệnh báo số điểm, khoảng cao độ, số lỗi/cảnh báo. Thêm 1 dòng trùng tên và 1 dòng Z = 0 vào bản sao tệp: cả hai bị báo kèm số dòng | | |
| 3 | `YT_KS_NHAPDIEM` → chọn tệp → Enter (tên nhóm = tên tệp) | COGO point xuất hiện đúng vị trí (X bản vẽ = Đông). So 3 điểm ngẫu nhiên với tệp: đúng Bắc/Đông/Z/mô tả. Prospector có Point Group tên tệp | | |
| 4 | `U` sau bước 3 | Toàn bộ điểm và Point Group bị hoàn tác bằng 1 lần U | | |
| 5 | `YT_KS_TAOMAT` → BanVe → Enter (mọi điểm) → tên `TN_THU` | Có TinSurface `TN_THU`; dòng lệnh báo số điểm dùng, số điểm bỏ | | |
| 6 | `YT_KS_BANGTOADO` → Tệp → Không sắp xếp → **Xuất Excel...** | Mở được .xlsx bằng Excel, tiếng Việt đúng, cột X/Y/Z dạng số 3 chữ số thập phân | | |
| 7 | `YT_SN_KHOILUONG`: mặt tự nhiên `TN_THU`, Mặt phẳng (điểm gốc, Z0, độ dốc 0,5 %), ranh giới, ô 20 m, Tam giác, tự ghép: Enter (33,33 %), ghép thủ công: nhập 1 cặp ô kề (vd H3:C12>H3:C11), tên khu A2_2, vẽ: Có | Lưới, cao độ nút, khối lượng ô vẽ trên layer YT_SN_*; chữ tiếng Việt không lỗi font. Bảng tổng đào/đắp | | |
| 8 | So tổng ở bước 7 với Volume Surface (TIN) của Civil 3D cùng ranh giới | So Tam giác (mặc định) với **Đa giác** và **Ô vuông**: chênh lệch với Civil 3D nhỏ (ghi lại %); Ô vuông có thể chênh nhiều hơn với địa hình gồ ghề | | |
| 9 | Bảng kết quả bước 7 → **Xuất Excel...** | Sheet "A2_2" giống bảng mẫu: tiêu đề gộp, Tên ô H1:C1..., Loại ô, CDTN/CDTK từng đỉnh, S/CĐ TB/V đắp và đào, ghi chú "k Đỉnh", khối TỔNG có công thức SUM. Ô lẻ < 1/3 ô và cặp nhập tay hiện "Ô GHÉP"; chạy lại với tự ghép 0 → tổng khối lượng gần như không đổi | | |
| 10 | `YT_SN_DOCDOC`: mặt phẳng 0,1 %, ô 10 m, độ dốc nhỏ nhất 0,3 | Mọi ô bị báo "Nhỏ hơn tối thiểu", hướng dốc đúng | | |
| 11 | `YT_DIENTICH` chọn vài polyline khép kín, 1 hatch, 1 polyline hở | Cộng đúng theo layer; polyline hở bị bỏ qua | | |
| 12 | `YT_DANHMUC` | `catalog.json` có 8 lệnh mới với schema đầu vào/đầu ra | | |

Ghi lỗi: chụp dòng lệnh + nội dung `%LOCALAPPDATA%\YFaster\journal.log` (mục cuối), gửi vào thread.
