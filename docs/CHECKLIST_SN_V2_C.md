# Checklist thử San nền v2 – đợt C (Civil 3D 2026)

Cài bản mới: tải artifact `YFaster-civil3d` của nhánh đợt C ở tab Actions, giải nén, đóng Civil 3D, bấm đúp `install.cmd`.
Chuẩn bị: bản vẽ đã thử đợt A/B (lô, lưới, mặt TN, mặt TK chung). Nên có một lô dùng mặt TK và biết khối lượng Volume Dashboard của lô đó.

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 1 | Tab **YT Civil 3D**, panel **San nền** | Có thêm nút: Cân bằng đào đắp, Tô màu ô, Biên mặt thiết kế | | |
| 2 | `YT_SN_KHOILUONG` → Tất cả → … → bóc hữu cơ `0` → vét bùn `0` → So với Volume Surface: **Có** | Dòng lệnh báo % chênh đắp/đào từng lô so với Civil 3D (tool − C3D). Không còn mặt tạm `YT_SN_KIEMTRA_…` trong Prospector. Excel có sheet KIEM TRA C3D | | |
| 3 | So % ở bước 2 với cách so tay ở đợt A (bước 6b) | Cùng mức chênh (vài %) | | |
| 4 | `YT_SN_KHOILUONG` → bóc hữu cơ `0.3` → vét bùn `0` | Bảng tổng hợp có thêm cột KL BÓC HỮU CƠ = diện tích × 0,3; khối lượng đắp tăng (mặt TN hạ 0,3 m), đào giảm; ghi chú báo CĐTN trên block là sau bóc | | |
| 5 | `YT_SN_LO` → Sửa → lô 2 → … → bóc hữu cơ riêng `0.5` → vét bùn `-` → tính lại | Lô 2 dùng 0,5, lô 1 vẫn dùng 0,3 chung | | |
| 6 | Đặt lại bóc hữu cơ chung `0` và lô 2 về `-` (YT_SN_LO → Sửa), tính lại | Bảng trở lại 6 cột như mẫu đơn vị (còn lô nào có độ dày riêng thì cột bóc vẫn hiện) | | |
| 7 | `YT_SN_CANBANG` → lô 1 → `CotSan` → hệ số 1 → 1 | Báo cốt san phẳng, đắp ≈ đào (chênh rất nhỏ); hỏi lưu cốt: Không | | |
| 8 | `YT_SN_CANBANG` → lô 1 → `CotSan` → hệ số dùng lại 1 → đầm nén 1.2 | Cốt thấp hơn bước 7; đắp × 1,2 ≈ đào | | |
| 9 | Làm lại bước 7, trả lời lưu cốt: **Có** → `YT_SN_LO` → Danh sách → `YT_SN_KHOILUONG` lô 1 | Lô 1 dùng cốt san phẳng vừa tìm; khối lượng đắp ≈ đào | | |
| 10 | `YT_SN_CANBANG` → Tất cả → `NangMat` → `Chung` | Báo một độ nâng chung (+/−) cho các lô dùng mặt TK (lô dùng cốt san phẳng được bỏ qua, có cảnh báo); tool không sửa mặt Civil 3D | | |
| 11 | `YT_SN_TOMAU` → Tất cả → bước `0` | Mỗi ô có hatch (layer YT_SN_TOMAU, trong suốt, nằm dưới block): đào sắc đỏ, đắp sắc xanh, đậm dần theo độ sâu; chú giải bên phải khu; dòng lệnh in số ô từng cấp | | |
| 12 | `YT_SN_TOMAU` lần nữa với bước `0.5` | Hatch và chú giải cũ bị thay, không chồng | | |
| 13 | `YT_SN_XOALO` → Tất cả → `H` | Xóa hatch tô màu của các lô và chú giải | | |
| 14 | `YT_SN_BIENMAT` → mặt TK chung → Tạo lô: Có → tên `BM` | Polyline biên mặt (layer YT_SN_BIENMAT) đúng biên ngoài mặt TK; có lô `BM`; `YT_SN_KHOILUONG` lô BM không còn ô "?" ở mép | | |
| 15 | `YT_SN_QUANLY` → tab Tính toán | Có ô Bóc hữu cơ, Vét bùn, ô "So với Volume Surface"; hàng nút Cân bằng…, Tô màu ô…, Biên mặt TK… | | |
| 16 | `U` sau bước 9, 11, 14 | Mỗi lần U hoàn tác trọn một lệnh | | |

Lưu ý:
- Hệ số dùng lại đất đào và hệ số đầm nén để người dùng nhập theo hồ sơ (mặc định 1), tool không tự đặt giá trị.
- Vùng tính "giao ranh lô với biên mặt TK" không cắt tự động; dùng `YT_SN_BIENMAT` để vẽ biên rồi tạo lô hoặc sửa ranh lô theo biên đó.

Ghi lỗi: chụp dòng lệnh + nội dung `%LOCALAPPDATA%\YFaster\journal.log` (mục cuối), gửi vào thread.
