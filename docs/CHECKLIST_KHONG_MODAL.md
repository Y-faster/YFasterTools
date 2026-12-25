# Checklist: hộp thoại không khóa bản vẽ (Khảo sát, San nền, CAD)

Quy tắc chung (Yan, 17/12/2026): mọi hộp thoại YFaster để người dùng chuyển qua lại với bản vẽ; mọi xuất Excel có thanh tiến trình, báo xong và hỏi mở tệp.

Cách thử chung cho từng mục: mở hộp thoại, **bấm vào bản vẽ** (pan, zoom, chọn đối tượng, gõ lệnh khác), rồi quay lại hộp thoại. Đạt khi bản vẽ không bị khóa và hộp thoại vẫn dùng được.

| # | Lệnh | Việc cần thử | Đạt khi |
|---|---|---|---|
| 1 | `YT_KS_BANGTOADO` | Mở bảng, thao tác bản vẽ, bấm **Chèn bảng vào CAD** | Hỏi điểm chèn trên dòng lệnh, chèn bảng, **bảng kết quả vẫn mở**; bấm Chèn lần hai được thêm bảng thứ hai |
| 2 | `YT_KS_SOATDIEM` | Mở bảng lỗi, zoom tới điểm lỗi trong khi bảng đang mở | Bảng không khóa bản vẽ |
| 3 | `YT_SN_KLNHANH`, `YT_SN_DOCDOC` | Như mục 1, thêm **Xuất Excel** | Có thanh tiến trình, báo xong, hỏi mở tệp |
| 4 | `YT_SN_KHOILUONG`, `YT_SN_TINHLAI` | Chèn bảng tổng hợp | Chèn xong hỏi "Chèn thêm bảng theo cột?"; trả lời Có thì hỏi điểm chèn bảng thứ hai |
| 5 | Palette San nền → thẻ Bảng & xuất → **Xuất Excel…** | Xuất tệp | Có thanh tiến trình, báo xong, hỏi mở tệp (trước đây ghi im lặng) |
| 6 | `YT_TONGDAI`, `YT_DIENTICH`, `YT_C3D_TUYEN` | Như mục 1 | Như mục 1 |
| 7 | `YT_DEMBLOCK` | Đếm, thao tác bản vẽ khi bảng mở; chạy lại lệnh lần nữa | Bảng mới thay bảng cũ (không chồng 2 cửa sổ). **Xuất Excel** có tiến trình |
| 8 | `YT_KHUNGTEN` | Sửa một ô, bấm **Ghi**; trong lúc form mở, zoom kiểm tra khung tên trên bản vẽ | Ghi ngay vào bản vẽ. Mỗi lần Ghi là một bước `U`. Xuất Excel có tiến trình |
| 9 | `YT_KHUNGTEN` khi mở 2 bản vẽ | Mở form ở bản vẽ A, chuyển sang bản vẽ B, bấm Ghi | Báo "Hộp thoại này làm việc với bản vẽ A…", không ghi nhầm bản vẽ B |
| 10 | `YT_IN_PDF` | Mở form, chuyển qua bản vẽ xem khung tên, quay lại bấm **Tải danh sách**, **Chọn khung mẫu**, rồi **In PDF** | Form đóng, in chạy như trước; tờ lỗi hiện bảng kết quả không khóa bản vẽ; cài đặt được nhớ cho lần sau |
| 11 | `YT_CAIDAT` | Mở, thao tác bản vẽ, bấm Lưu | Dòng lệnh báo "Đã lưu cài đặt…" |
| 12 | `YT_GIOITHIEU` (Giới thiệu) | Mở, gọi lại lệnh lần nữa | Chỉ một cửa sổ, lần gọi sau đưa cửa sổ lên trước |
| 13 | Bất kỳ mục trên khi AutoCAD đang chạy lệnh khác (vd đang LINE) | Bấm Chèn bảng / In PDF | Báo "AutoCAD đang bận lệnh khác…", không lỗi |

**Nhấp đúp để phóng tới đối tượng** (Yan báo 25/12: chưa có ở Khảo sát, San nền, Giao thông). Nhấp đúp một dòng (hoặc chọn dòng rồi Enter); bảng vẫn mở để nhấp dòng khác.

| # | Lệnh | Thao tác | Kết quả mong đợi |
|---|---|---|---|
| 14 | `YT_KS_SOATDIEM` (cả nguồn Tep và Diem) | Nhấp đúp dòng lỗi/cảnh báo | Phóng tới điểm đó (khung ~10 m). Dòng "Dòng không đọc được" không có tọa độ nên không phóng |
| 15 | `YT_KS_BANGTOADO` | Nhấp đúp một dòng | Phóng tới điểm (cột X là Bắc, đã đổi đúng trục bản vẽ) |
| 16 | `YT_SN_DOCDOC` | Nhấp đúp ô vi phạm | Phóng tới ô đó kèm các ô kề |
| 17 | `YT_C3D_TUYEN` | Nhấp đúp một tuyến | Phóng vừa cả tuyến |
| 18 | `YT_GT_CONG` | Nhấp đúp một đỉnh | Phóng tới đường cong (từ TĐ tới TC) |
| 19 | `YT_GT_COC`, `YT_GT_BANGCOC` | Nhấp đúp **tên tuyến** trong bảng tuyến | Phóng vừa tuyến; ô đánh dấu và ô chọn trắc dọc/nhóm vẫn thao tác như cũ |
| 20 | `YT_GT_COC` → bảng cọc bổ sung | Nhấp đúp **ô đầu dòng** (ô xám bên trái) của một cọc | Phóng tới lý trình cọc trên tuyến của cọc; cọc "(tuyến đang rải)" khi đánh dấu nhiều tuyến thì báo chọn tuyến |
| 21 | Mục 14–20 khi đã chuyển sang bản vẽ khác | Nhấp đúp | Báo "Bảng này thuộc bản vẽ …", không phóng nhầm bản vẽ |

Ghi chú:
- Hộp thoại chọn tệp, chọn thư mục của Windows vẫn modal (chuẩn Windows), không thuộc phạm vi.
- Form Cấp điện (PR 15) làm riêng trong PR đó.
- Test `UiSourceRulesTests.NoModalYFasterDialogs` chặn `ShowModalDialog` trong mã nguồn từ nay.
