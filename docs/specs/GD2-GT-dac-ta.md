# Đặc tả GĐ2 Giao thông — đợt 1 (lệnh P1)

Phạm vi: 2 lệnh ưu tiên P1 của nhóm Giao thông trong kế hoạch triển khai: rải cọc (`YT_GT_COC`) và bảng yếu tố cong
(`YT_GT_CONG`). Quy tắc chung giữ như `GD0-dac-ta.md`, `GD1-dac-ta.md`: Core `netstandard2.0` không PackageReference, lõi tính
toán thuần có kiểm thử, mỗi lệnh có dịch vụ headless `CommandService<TIn,TOut>` + DTO có mô tả (danh mục lệnh / MCP bridge).

Các lệnh P2 (band trắc dọc, trắc ngang hàng loạt, khối lượng theo trắc ngang, QA/QC theo cấp đường) làm ở đợt sau.

## Quy ước

- Tọa độ bảng: X = Bắc, Y = Đông (như Khảo sát). Hình học nội bộ dùng trục bản vẽ (x = Đông, y = Bắc).
- Lý trình hiển thị `Km1+234.56` (`StationFormatter`), nhập được dạng số mét hoặc `Km1+234.56` (`StationParser`).
- Lý trình gốc của Alignment; **chưa xét phương trình lý trình** (station equation): có phương trình thì lệnh cảnh báo.
- Đào(−)/Đắp(+) = cao độ thiết kế − cao độ tự nhiên.

## Lệnh

| Lệnh | Panel | Ghi bản vẽ | Dịch vụ / DTO | Việc làm |
|---|---|---|---|---|
| `YT_GT_COC` | Giao thông | Có (khi Draw) | `StakeoutService` / `StakeoutInput` → `StakeoutResult` | Rải cọc, vẽ vạch + tên cọc, bảng tọa độ + cao độ TN/TK, .xlsx |
| `YT_GT_CONG` | Giao thông | Không | `CurveTableService` / `CurveTableInput` → `CurveTableResult` | Bảng yếu tố cong mọi đỉnh, .xlsx mỗi tuyến một sheet |

Cả hai nhận tuyến đã chọn sẵn (PICKFIRST). `YT_GT_COC` mở hộp thoại WinForms `StakeoutForm` (nhớ tham số lần trước trong phiên).
`YT_GT_CONG` hỏi chọn tuyến trên màn hình, Enter = mọi tuyến.

## Đọc hình học tuyến (`AlignmentReader` → `AlignmentGeometry`)

- Duyệt `Alignment.Entities` → từng sub-entity: Line → đoạn thẳng, Arc → cung (bán kính), Spiral → chuyển tiếp; lấy lý trình đầu/cuối.
- Tọa độ điểm theo lý trình: `Alignment.PointLocation(station, 0)`.
- Hướng tuyến tại một lý trình: sai phân bậc 2 một phía, bước 0,01 m. Tại TĐ lấy phía sau (đoạn thẳng → chính xác), tại TC lấy phía trước.

## Gom đỉnh (`CurveGrouper`)

- Chuỗi phân đoạn không thẳng liền nhau (lệch lý trình ≤ 1 mm) tách theo cung tròn; mỗi cung là một đỉnh Đ1, Đ2... theo lý trình.
- Chuyển tiếp trước cung đầu / sau cung cuối gắn vào cung đó. Giữa hai cung có m chuyển tiếp: (m+1)/2 cái đầu thuộc cung trước.
- Hai cung liền nhau (cong ghép, cong ngược chiều không đoạn chêm) là hai đỉnh, có ghi chú. Chuỗi chỉ có chuyển tiếp: một đỉnh không R.

## Yếu tố cong (`CurveElementCalculator`)

| Yếu tố | Cách tính |
|---|---|
| Đỉnh | Giao tiếp tuyến tại TĐ và tại TC |
| α, hướng rẽ | Cộng dồn góc quay của hướng tuyến lấy mẫu mỗi ≤ 2 m từ TĐ tới TC (đúng cả cong quay > 180°); dương (ngược chiều kim đồng hồ) = rẽ trái. Hiển thị độ-phút-giây. α ≥ 179° không tính đỉnh |
| T1, T2 | Khoảng cách TĐ→Đỉnh, Đỉnh→TC. Hiển thị "T1 / T2" khi lệch > 1 cm |
| P (phân cự) | Khoảng cách Đỉnh → điểm giữa lý trình (TĐ+TC)/2. Đúng cho cong đối xứng; không đối xứng thì ghi chú gần đúng |
| K | TC − TĐ (kể cả chuyển tiếp) |
| Lct đầu/cuối | NĐ − TĐ, TC − NC |
| Lý trình đỉnh | TĐ + T1 |

Kiểm thử: cung tròn đơn so với R·tan(α/2), R(sec(α/2) − 1), R·α; chuyển tiếp clothoid so với công thức (R+p)tan(α/2)+t,
p = L²/24R − L⁴/2688R³, t = L/2 − L³/240R² (sai số < 1 cm).

## Rải cọc (`StakeoutBuilder`)

| Loại | Tên | Vị trí |
|---|---|---|
| Km | `Km1` | Bội 1000 m |
| H | `H1`..`H9` | Bội 100 m không phải bội 1000. Lý trình âm đặt tên đối xứng như `-Km0+100.00`: `-H1`, `-Km1` |
| Đường cong | `TĐn`, `NĐn`, `Pn`, `NCn`, `TCn` (n = số đỉnh) | Theo đỉnh; NĐ/NC chỉ khi có chuyển tiếp |
| Bổ sung | Tên người dùng | Lý trình nhập (ngoài tuyến → bỏ, ghi chú) |
| Đầu/cuối tuyến | `Đầu tuyến`, `Cuối tuyến` | Lý trình đầu/cuối |
| Chi tiết | `DetailPrefix` + số (mặc định `C1, C2...`) | Bội `DetailInterval` (mặc định 20 m) trên đoạn thẳng, bội `CurveInterval` trong (TĐ, TC) |

- Cọc cách nhau ≤ 5 mm gộp; tên theo loại ưu tiên Km > H > đường cong > bổ sung > đầu/cuối > chi tiết; tên khác ghi vào cột Ghi chú.
- Cọc chi tiết đánh số liên tục theo lý trình sau khi gộp.
- Khoảng cách lẻ = lý trình − lý trình cọc trước; cộng dồn = lý trình − lý trình đầu tuyến.
- Cao độ TN: mặt `SurfaceName` tại tọa độ cọc (ngoài mặt → trống). Cao độ TK: `Profile.ElevationAt` của `ProfileName` (ngoài trắc dọc → trống).
- Giới hạn 100 000 cọc.

## Vẽ cọc

- Vạch cọc dài `TickLength`, vuông góc tuyến, chia đều hai bên tim; tên cọc đặt nối tiếp đầu vạch phía trái tuyến, chạy theo vạch,
  tự lật 180° để luôn đọc được. Layer `LayerName` (mặc định `YT_GT_COC`, màu 1), kiểu chữ `YT_Arial`.
- Mọi vạch/chữ gắn XData ứng dụng `YT_GT`: `COC`, handle tuyến, tên cọc. Thêm tên tuyến ở cuối XData. `ReplaceOld` xóa đối tượng có XData của cùng tuyến (khớp handle hoặc tên) trước khi vẽ; đối tượng trên layer khóa được giữ lại kèm ghi chú; layer vẽ đang khóa thì lệnh dừng và báo.
- Cả lệnh nằm trong 1 transaction: một lần `U` hoàn tác toàn bộ.

## Câu hỏi cần bộ môn Giao thông chốt (ghi trong CHECKLIST_GT)

1. Tên cọc chi tiết: `C1, C2...` (mặc định) hay chỉ số `1, 2...` hay đánh số mọi cọc?
2. Có bỏ cọc chi tiết quá gần cọc chính (ví dụ < 1 m, như C27 cách P1 0,28 m) không?
3. Bảng yếu tố cong cần thêm cột nào (độ mở rộng, siêu cao isc, chiều dài đoạn chêm, phương vị)?
4. Vị trí và kiểu ghi tên cọc trên bình đồ (bên trái/phải, kèm lý trình, cỡ chữ theo tỉ lệ bản vẽ)?
