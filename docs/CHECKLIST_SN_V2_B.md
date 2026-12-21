# Checklist thử San nền v2 – đợt B (Civil 3D 2026)

Cài bản mới: tải artifact `YFaster-civil3d` của nhánh đợt B ở tab Actions, giải nén, đóng Civil 3D, bấm đúp `install.cmd`.
Chuẩn bị: dùng lại bản vẽ đã thử đợt A (2 lô `A1`, `A2`, lưới và khối lượng đã tính bằng `YT_SN_KHOILUONG`). Mặt TK nên có
cả vùng đào và vùng đắp để có đường phân cách.

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 1 | Tab **YT Civil 3D**, panel **San nền** | Có thêm các nút: Đường phân cách, Xóa kết quả, Gộp ô, Hiển thị block, Nhãn ranh lô | | |
| 2 | `YT_SN_PHANCACH` → Tất cả → Enter bước lưới mịn mặc định | Polyline layer YT_SN_PHANCACH (màu 6) chạy theo ranh giới đào/đắp (h = 0) trong từng lô, không ra ngoài ranh; vùng trũng khép kín thì đường khép kín. Dòng lệnh báo số đường, tổng chiều dài | | |
| 3 | Đối chiếu bước 2 với block ô | Đường phân cách nằm giữa ô chữ đỏ (đào) và ô chữ vàng (đắp); bật block nút: hai bên đường chênh cao trái dấu | | |
| 4 | Chạy lại bước 2 với bước lưới mịn nhỏ hơn (vd 1 m) | Đường cũ bị xóa, đường mới mịn hơn, không chồng | | |
| 5 | `YT_SN_XOALO` → Chọn tên `A2` → `P` (PhanCach) | Chỉ đường phân cách của A2 bị xóa; block ô, nút, lưới của A2 và mọi thứ của A1 giữ nguyên | | |
| 6 | `YT_SN_XOALO` → Chọn tên `A2` → `O` (block ô); thử thêm `N` (block nút), `G` (viền ghép) | Chỉ loại đã chọn của A2 bị xóa. Sau đó `YT_SN_TINHLAI` vẫn tính và vẽ lại A2 | | |
| 7 | `YT_SN_GOPO` → Gộp → chọn block một ô lẻ nhỏ dọc ranh → chọn block ô kề cạnh | Lô được tính lại; hai ô thành một ô ghép (viền vàng YT_SN_GHEP), block mang tên ô nhận, khối lượng = tổng hai ô | | |
| 8 | `YT_SN_GOPO` → Gộp → chọn 2 ô không kề cạnh (chéo hoặc cách xa) | Báo "không kề cạnh", không đổi gì | | |
| 9 | `YT_SN_GOPO` → Bỏ ghép → chọn block ô ghép ở bước 7 | Hai ô tách lại như trước bước 7 | | |
| 10 | `YT_SN_HIENTHI` → tỉ lệ 1,5 → màu đào 5, màu đắp 3 | Mọi block ô, nút đổi cỡ tại chỗ (không lệch vị trí); chữ khối lượng ô đào xanh dương, ô đắp xanh lá. Không cần tính lại | | |
| 11 | `YT_SN_HIENTHI` → Enter giữ nguyên tỉ lệ → Enter màu | Không đổi gì; tỉ lệ vẫn tự động theo cạnh ô (đổi cạnh ô ở `YT_SN_LUOI` rồi tính lại thì block đổi cỡ theo) | | |
| 12 | Khóa layer YT_SN_O rồi làm lại bước 10 | Vẫn cập nhật được, không lỗi "eOnLockedLayer" | | |
| 13 | `YT_SN_QUANLY` → tab **Hiển thị** | Có ô tỉ lệ, màu đào/đắp, màu layer CĐTN/CĐTK/chênh cao kèm ô màu xem trước; bấm "Áp dụng cho mọi lô" → như bước 10 | | |
| 14 | `YT_SN_QUANLY` → tab **Tính toán** | Có hàng nút Đường phân cách, Gộp ô…, Xóa kết quả… chạy đúng lệnh tương ứng | | |
| 15 | `YT_SN_KHOILUONG` → Tất cả (sau khi cài bản này) | Tại giao lưới – ranh và đỉnh ranh không còn block nút đè nhau mà là nhãn MLEADER (layer YT_SN_NHAN): mũi tên chỉ đúng điểm trên ranh, nhãn nằm ngoài lô, bố cục như block nút: CĐTN trái | CĐTK phải trên gạch ngang, chênh cao dưới phải; đường dẫn nối vào cạnh khung gần điểm, nhãn bên trái hay bên phải ranh đều không cắt chữ; nút lưới bên trong lô vẫn là block nút | | |
| 16 | Kéo vài nhãn (grip) ra chỗ thoáng → `YT_SN_TINHLAI` | Giá trị cập nhật, nhãn đã kéo giữ nguyên chỗ | | |
| 17 | `YT_SN_NHANLO` → Tất cả → Nhãn kéo được → Đặt lại | Mọi nhãn về vị trí mặc định ngoài ranh | | |
| 18 | `YT_SN_NHANLO` → Block nút, rồi chạy lại → Không ghi | Lần 1: điểm trên ranh là block nút như đợt A; lần 2: không còn gì tại điểm trên ranh | | |
| 19 | `YT_SN_HIENTHI` đổi tỉ lệ; `YT_SN_XOALO` → `M` (MLeader) | Nhãn đổi cỡ theo tỉ lệ; xóa theo loại chỉ xóa nhãn | | |
| 20 | `U` sau bước 2, 7, 10 | Mỗi lần U hoàn tác trọn một lệnh | | |
| 21 | Lưu, đóng, mở lại → `YT_SN_KHOILUONG` cho A1 | Ô ghép tay bước 7 (nếu chưa bỏ) và màu, tỉ lệ bước 10 được giữ | | |

Lưu ý: tỉ lệ và màu ở `YT_SN_HIENTHI` là thiết lập chung của bản vẽ; chọn lô chỉ giới hạn block được cập nhật ngay.
Cách ghi điểm trên ranh lô (`YT_SN_NHANLO`) cũng là thiết lập chung; mặc định là nhãn MLEADER. Cắt lưới theo biên mặt TK chuyển sang đợt C.

Ghi lỗi: chụp dòng lệnh + nội dung `%LOCALAPPDATA%\YFaster\journal.log` (mục cuối), gửi vào thread.
