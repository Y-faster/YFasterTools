# Checklist thử San nền v2 – đợt A (Civil 3D 2026)

Cài bản mới: tải artifact `YFaster-civil3d` của nhánh đợt A ở tab Actions, giải nén, đóng Civil 3D, bấm đúp `install.cmd`.
Chuẩn bị: bản vẽ có mặt tự nhiên (TIN), mặt thiết kế, 2 polyline khép kín làm 2 lô (một lô nên lõm hoặc xiên), một mặt thiết kế
thứ hai (hoặc biết một cốt san phẳng) để thử lô dùng mặt riêng. Biết trước khối lượng Volume Surface của Civil 3D cho từng lô để so.

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 1 | Tab **YT Civil 3D**, panel **San nền** | Có các nút: Bảng điều khiển San nền, Lô san nền, Lưới san nền, Khối lượng nhiều lô, Tính lại, Kiểm tra độ dốc, Khối lượng nhanh | | |
| 2 | `YT_SN_LO` → Thêm → chọn ranh lô 1 → tên `A1` → Mặt chung | Dòng lệnh báo đã thêm lô, diện tích đúng | | |
| 3 | `YT_SN_LO` → Thêm → ranh lô 2 → tên `A2` → Mặt riêng (chọn mặt thứ hai) hoặc Cốt san phẳng | Đã thêm lô `A2`. `YT_SN_LO` → Danh sách: 2 lô, đúng mặt thiết kế | | |
| 4 | `YT_SN_LUOI` → chọn mặt TN, mặt TK chung → ô 10 m → Góc: Tự động → Gốc: Góc hình bao → tự ghép Enter | Lưới (layer YT_SN_LUOI) chỉ nằm trong 2 lô, xoay theo cạnh dài của lô; dòng lệnh báo góc, gốc, số đoạn | | |
| 5 | Chạy lại `YT_SN_LUOI` → Góc: Theo 2 điểm (chọn một cạnh ranh) | Lưới cũ bị xóa, lưới mới song song cạnh đã chọn | | |
| 6 | `YT_SN_KHOILUONG` → Tất cả → Tam giác → 2 → Xóa kết quả cũ: Có | Mỗi ô có block YT_SN_O (tên ô, diện tích, khối lượng ròng, chiều cao TB), chữ khối lượng đỏ ở ô đào, vàng ở ô đắp; mỗi nút lưới trong lô và mỗi điểm trên ranh (giao lưới – ranh, đỉnh ranh) có block YT_SN_NUT (CĐTN trái, CĐTK phải, chênh cao dưới phải; layer YT_SN_TN/TK/CC); ô dọc biên có khối lượng, không còn "?" khi mặt TK chỉ phủ tới ranh lô; ô ghép viền vàng (YT_SN_GHEP). Chữ đọc được (không lộn ngược) | | |
| 6b | So với Civil 3D: tạo TIN Volume Surface (EG → mặt TK) có boundary ngoài = đúng polyline ranh lô, xem Volume Dashboard | Tổng đào, đắp chênh với Civil 3D ở mức sai số lưới (ô 20 m thường dưới vài %); diện tích tổng = diện tích ranh | | |
| 7 | Bảng kết quả bước 6 | "BẢNG TỔNG HỢP KHỐI LƯỢNG": STT, TÊN LÔ, DT/KL đắp, DT/KL đào, dòng TỔNG | | |
| 8 | Nút **Chèn bảng vào CAD** → chọn điểm → Enter chiều cao chữ → Có (chèn thêm bảng theo cột) | 2 bảng AutoCAD (layer YT_SN_BANG) giống mẫu: bảng tổng hợp theo lô và "BẢNG KHỐI LƯỢNG" theo Cột 1..n + TỔNG; tiếng Việt đúng | | |
| 9 | Bảng kết quả → **Xuất Excel...** | Sheet TONG HOP, THEO COT (cột/hàng TỔNG có công thức SUM) và mỗi lô một sheet "BẢNG THỐNG KÊ CHI TIẾT" như GĐ1 | | |
| 10 | So tổng từng lô ở bước 7 với Volume Surface của Civil 3D cùng ranh | Chênh lệch nhỏ (ghi lại %). Ô lẻ: S đắp + S đào không lớn hơn diện tích ô | | |
| 11 | Chạy lại bước 6 hai lần | Không có block chồng lên nhau (kết quả cũ đã xóa); đối tượng người dùng tự vẽ không bị xóa | | |
| 12 | Sửa mặt TK (nâng vài điểm) → `YT_SN_TINHLAI` | Khối lượng đổi, block vẽ lại, không chồng | | |
| 13 | Lưu, đóng, mở lại bản vẽ → `YT_SN_LO` → Danh sách | Còn đủ 2 lô, mặt, lưới và khối lượng lần tính gần nhất | | |
| 14 | `YT_SN_QUANLY` | Bảng neo cạnh màn hình, không chặn bản vẽ. Tab Lô đất: 2 lô, trạng thái Đã tính; nhấp đúp → phóng tới lô. Tab Lưới: đúng thiết lập. Tab Tính toán: bỏ chọn A2, bấm Tính → chỉ A1 được vẽ lại. Tab Bảng & xuất: Xuất Excel, Chèn bảng tổng hợp/theo cột hoạt động | | |
| 15 | Tab Lô đất → chọn A2 → Xóa | Lô A2 và mọi block/lưới của A2 bị xóa; A1 giữ nguyên | | |
| 16 | `U` sau bước 6 | Toàn bộ block/lưới vừa vẽ bị hoàn tác bằng 1 lần U | | |
| 17 | Bảng kết quả của lệnh khác (vd `YT_KS_BANGTOADO`, `YT_TONGDAI`) | Có nút **Chèn bảng vào CAD**, chèn được bảng đang hiển thị | | |
| 18 | `YT_SN_KLNHANH` (cách làm v1: một ranh, mặt phẳng nghiêng) | Chạy như bước 7 của CHECKLIST_GD1 | | |

Ghi lỗi: chụp dòng lệnh + nội dung `%LOCALAPPDATA%\YFaster\journal.log` (mục cuối), gửi vào thread.
