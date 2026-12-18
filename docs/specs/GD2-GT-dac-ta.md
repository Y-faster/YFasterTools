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
| `YT_GT_COC` | Giao thông | Có (khi CreateSampleLines) | `StakeoutService` / `StakeoutInput` → `StakeoutBatchResult` | Rải cọc thành Sample Line Civil 3D cho một hoặc nhiều tuyến |
| `YT_GT_BANGCOC` | Giao thông | Không | `StakeExportService` / `StakeExportInput` → `StakeExportResult` | Đọc Sample Line đã chốt của các tuyến, bảng tọa độ + cao độ TN/TK, .xlsx TỔNG HỢP + mỗi tuyến một sheet |
| `YT_GT_CONG` | Giao thông | Không | `CurveTableService` / `CurveTableInput` → `CurveTableResult` | Bảng yếu tố cong mọi đỉnh, .xlsx mỗi tuyến một sheet |

Cả ba nhận tuyến đã chọn sẵn (PICKFIRST). `YT_GT_CONG` hỏi chọn tuyến trên màn hình, Enter = mọi tuyến.

Góp ý Yan 17/12/2026 (đã làm):
- Hộp thoại không modal (`AcApp.ShowModelessDialog`): `StakeoutForm` (YT_GT_COC), `StakeExportForm` (YT_GT_BANGCOC), bảng kết quả
  YT_GT_CONG. Nút sửa bản vẽ/chọn trên màn hình chạy qua `DocumentCollection.ExecuteInCommandContextAsync` (khóa bản vẽ, một nhóm Undo,
  dùng được `Editor.GetSelection`). Hộp thoại gắn với bản vẽ lúc mở; gọi lệnh ở bản vẽ khác thì mở lại cho bản vẽ đó; gọi lại lệnh
  cùng bản vẽ thì đọc lại danh sách (có nút Làm mới).
- Chọn tuyến: bảng nhiều tuyến (ô chọn, trắc dọc, nhóm, tình trạng "Chưa rải"/"Đã rải n cọc"), nút **Chọn trên màn hình**, lọc tuyến
  chưa rải. Kế hoạch tổng không có lệnh rải cọc mọi tuyến nên gộp vào YT_GT_COC (cùng quy tắc cọc, cùng style cho các tuyến đã chọn).
- Xuất bảng tọa độ tách khỏi rải cọc: YT_GT_BANGCOC, dùng sau khi chốt cọc (kể cả tuyến nút giao). Cọc đọc từ Sample Line hiện có:
  cọc dời/đổi tên/thêm tay đều vào bảng; STT, khoảng cách tính lại theo lý trình.
- Mọi xuất Excel của GT: thanh tiến trình, thông báo xong, hỏi mở tệp (`GtExcelExport`; chuyển sang `ExportRunner` chung khi
  nhánh giao diện chung vào main).

Góp ý Yan 17/12/2026 lần 2 (đã làm):
- Rải 17 tuyến chỉ được 5: Civil 3D từ chối `SampleLine.Create` ở mọi cọc của 12 tuyến (journal: 197 ghi chú/lượt) nhưng tuyến vẫn
  tính "đã rải". Nay: mỗi cọc thử lần lượt 2 điểm → 3 điểm qua tim → đổi tên an toàn → bề rộng 5 m → tạo theo lý trình
  (`SampleLine.Create(name, group, station)`); `StakeoutResult.FailedCount`; bảng **Kết quả rải cọc** (`StakeoutReportForm`) theo tuyến;
  nhật ký `%LOCALAPPDATA%\YFaster\YT_GT_COC.log` (tham số, ghi chú, lỗi Civil 3D từng cọc kèm tọa độ, hướng) để tìm nguyên nhân gốc.
- NGUYÊN NHÂN GỐC (YT_GT_COC.log 17/12 14:15): `ArgumentException: Sample line name should not duplicate` — tên Sample Line phải
  duy nhất trong CẢ bản vẽ, không chỉ trong nhóm. Nay tên Sample Line = "<tuyến> - <cọc>" (`SampleLineNameWithAlignment`, mặc định
  true; false = chỉ tên cọc, trùng mới thêm tuyến), kiểm tra trùng với Sample Line của mọi nhóm mọi tuyến. Tên cọc trong bảng tọa độ
  lấy từ XData nên không đổi.
- Cọc bổ sung: chọn/xóa dòng (Xóa dòng chọn, Xóa hết, phím Delete), **Lấy điểm trên màn hình** (lý trình = chân vuông góc trên
  tuyến gần nhất), cột Ghi chú.
- Cọc nút giao tự phát sinh (`JunctionFinder` ở Core, `JunctionReader` đọc bản vẽ). Tim tuyến = Alignment loại Centerline/Rail lấy
  điểm mỗi 1 m + đầu/cuối phân đoạn, lý trình tinh chỉnh bằng `Alignment.StationOffset`.
  - `NG`: điểm giao tim tuyến được rải với mọi tim tuyến khác (kể cả tuyến không rải); nút chữ T khi đầu/cuối tuyến cách tim
    tuyến kia ≤ 1 m (hai tuyến nối đuôi không tính).
  - `BV`: hai đầu cung bó vỉa (tuyến Curb Return; ARC và đoạn cung polyline bán kính ≤ 50 m trên `CurbLayer`) chiếu vuông góc về
    tim tuyến gần nhất trong `JunctionMaxOffset` (30 m); chỉ nhận cung có hai đầu về hai tuyến khác nhau.
  - Đánh số theo lý trình trên từng tuyến; cọc trùng lý trình: NG/BV xếp sau Đầu/Cuối tuyến, trước cọc chi tiết.
  - Hộp thoại: **Tìm cọc nút giao** xem trước trong bảng cọc bổ sung để xóa bớt rồi rải; không bấm Tìm thì lệnh tự tìm khi rải.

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

## Cọc trên bản vẽ: Sample Line Civil 3D

Yan chốt 16/12/2026: mọi cọc phải là đối tượng Sample Line của Civil 3D (cọc động theo tuyến), style chọn từ template có sẵn;
không dùng text/line thay cọc.

- Nhóm: Sample Line Group `SampleLineGroupName` trên tuyến (mặc định `<tuyến> - Cọc`); chưa có thì tạo (`SampleLineGroup.Create`).
- Mỗi cọc một Sample Line (`SampleLine.Create(tên, nhóm, 2 điểm)`): đoạn vuông góc tuyến tại lý trình cọc, rộng `SwathLeft`
  bên trái và `SwathRight` bên phải. Tên Sample Line = tên cọc, duy nhất trong nhóm: cọc H lặp ở các km thêm hậu tố
  `H1 (Km1)`; trùng tên có sẵn thêm `_2`.
- Style: `SampleLineStyleName` lấy từ `Styles.SampleLineStyles` của bản vẽ (từ template); trống = mặc định Civil 3D.
- Nhãn (sửa lỗi 17/12: rải lại không đổi nhãn): `LabelStyleName` có giá trị → đặt `DefaultSamplineLabelStyleId` của nhóm, đổi
  `StyleId` mọi nhóm nhãn `GetAvailableSampleLineLabelGroupIds()` sang style đó, nhóm chưa có nhãn thì `SampleLineLabelGroup.Create`.
  Trống = giữ nguyên nhãn. `RemoveLabels` = xóa nhãn của nhóm. Style Sample Line cũng đặt làm `DefaultSamplineStyleId` của nhóm.
- `SampleSurface`: đánh dấu lấy mẫu mặt `SurfaceName` trong nguồn lấy mẫu của nhóm (chuẩn bị trắc ngang).
- Sample Line gắn XData `YT_GT`: `COC`, handle tuyến, tên cọc, tên tuyến, tên nhóm, loại cọc (int), tên Sample Line lúc tạo
  (để biết người dùng đổi tên). Nhóm gắn XData `YT_GT`: `NHOM`, trắc dọc, mặt đã dùng (YT_GT_BANGCOC lấy làm mặc định). `ReplaceOld` xóa Sample Line YFaster trong đúng
  nhóm (và vạch/chữ cọc của bản thử trước) trước khi tạo; Sample Line người dùng tự tạo không bị xóa. Đối tượng trên layer khóa giữ lại.
- Cả lần rải (nhiều tuyến) nằm trong 1 transaction: một lần `U` hoàn tác toàn bộ. Rải nhiều tuyến: tuyến lỗi được bỏ, ghi chú,
  tuyến khác vẫn rải. Cọc bổ sung ghi tuyến; cọc không ghi tuyến chỉ dùng khi rải một tuyến.

## Câu hỏi cần bộ môn Giao thông chốt (ghi trong CHECKLIST_GT)

1. Tên cọc chi tiết: `C1, C2...` (mặc định) hay chỉ số `1, 2...` hay đánh số mọi cọc?
2. Có bỏ cọc chi tiết quá gần cọc chính (ví dụ < 1 m, như C27 cách P1 0,28 m) không?
3. Bảng yếu tố cong cần thêm cột nào (độ mở rộng, siêu cao isc, chiều dài đoạn chêm, phương vị)?
4. Bề rộng Sample Line trái/phải mặc định (đang 20 m) và style/label style nào trong template của đơn vị dùng cho cọc?
5. Đã chốt 17/12: tự phát sinh cọc nút giao tại giao tim tuyến và đầu/cuối bó vỉa.
6. Đã chốt 17/12: `NG1/BV1` theo từng tuyến; sửa tên cọc hàng loạt/từng tuyến là chức năng riêng ở giai đoạn sau.
7. Cung bó vỉa trong bản vẽ đơn vị: Curb Return, ARC hay polyline? Layer nào?
