# Đặc tả GĐ1 — Khảo sát, San nền (Civil 3D) và Thống kê (CAD)

Phạm vi theo yêu cầu Yan duyệt ngày 13/12/2026. Quy tắc chung giữ như `GD0-dac-ta.md` (Core `netstandard2.0` không
PackageReference, tên lệnh `YT_` qua `CommandNameRules`, mọi lệnh có dịch vụ headless `CommandService<TIn,TOut>`).

## Quy ước dữ liệu

- **Tọa độ:** trắc địa VN dùng X = Bắc, Y = Đông; bản vẽ AutoCAD/Civil 3D có trục X = Đông, Y = Bắc. DTO dùng tên
  `Northing`/`Easting` cho điểm đo; bảng xuất ghi "X (Bắc)", "Y (Đông)". Lưới san nền dùng `x`/`y` của bản vẽ.
- **Chiều cao đào đắp:** h = Z thiết kế − Z tự nhiên. h > 0 đắp, h < 0 đào. Khối lượng đào/đắp luôn là số dương.
- **Đơn vị:** bản vẽ tính bằng mét.
- **Ngưỡng tiêu chuẩn:** không tự điền số liệu. Lệnh lấy từ tham số người dùng; bỏ trống thì đọc `config/standards.vi.json`
  (hiện mọi giá trị `null`) và ghi đè bởi `%LOCALAPPDATA%\YFaster\standards.override.json`. Không có giá trị thì chỉ thống kê.

## Lệnh

| Lệnh | Panel | Ghi bản vẽ | Dịch vụ / DTO | Việc làm |
|---|---|---|---|---|
| `YT_KS_NHAPDIEM` | Khảo sát | Có | `ImportPointsService` / `ImportPointsInput` → `ImportPointsResult` | Đọc tệp TXT/CSV, soát, tạo COGO point + Point Group |
| `YT_KS_CHUDIEM` | Khảo sát | Có | `TextToPointsService` / `TextToPointsInput` → `ImportPointsResult` | Chữ cao độ TEXT/MTEXT → COGO point |
| `YT_KS_SOATDIEM` | Khảo sát | Không | `CheckPointsService` / `CheckPointsInput` → `CheckPointsResult` | Soát điểm từ tệp hoặc COGO point |
| `YT_KS_TAOMAT` | Khảo sát | Có | `BuildSurfaceService` / `BuildSurfaceInput` → `BuildSurfaceResult` | Dựng TinSurface, bỏ điểm trống/trùng |
| `YT_KS_BANGTOADO` | Khảo sát | Không | `CoordinateTableService` / `CoordinateTableInput` → `CoordinateTableResult` | Bảng tọa độ, ghi .xlsx |
| `YT_SN_KHOILUONG` | San nền | Có | `GridVolumeService` / `GridVolumeInput` → `GridVolumeResult` | Khối lượng lưới ô vuông, vẽ lưới, ghi .xlsx |
| `YT_SN_DOCDOC` | San nền | Không | `SlopeCheckService` / `SlopeCheckInput` → `SlopeCheckResult` | Độ dốc mặt thiết kế theo ô |
| `YT_TONGDAI` | Thống kê (CAD) | Không | `LengthByLayerService` / `LayerStatsInput` → `LayerStatsResult` | Chiều dài theo layer (thêm bản headless) |
| `YT_DIENTICH` | Thống kê (CAD) | Không | `AreaByLayerService` / `LayerStatsInput` → `LayerStatsResult` | Diện tích theo layer |

Mọi bảng kết quả (`TableResultForm`) có nút **Xuất Excel...** (.xlsx, hoặc .csv nếu chọn đuôi .csv).
Lệnh có bảng riêng (tọa độ, khối lượng) xuất workbook định dạng sẵn qua `ExcelWorkbookFactory`.

## Đọc tệp điểm (`PointFileParser`)

- Mã hóa: UTF-8 (có/không BOM); không phải UTF-8 hợp lệ thì đọc theo mã trang mặc định (chỉ ảnh hưởng cột mô tả).
- Bỏ dòng trống, dòng bắt đầu `#` hoặc `//`, tối đa 5 dòng tiêu đề đầu tệp (dòng không có 3 số liên tiếp).
- Dấu phân cách tự nhận: tab > chấm phẩy > phẩy > khoảng trắng (theo đa số 50 dòng đầu). Dấu phẩy thập phân được nhận khi
  dấu phân cách không phải phẩy.
- Thứ tự cột: `PNEZD`, `PENZD`, `NEZD`, `ENZD` hoặc `TuDong`. Tự nhận: có tên điểm nếu cột 1–3 là số; Bắc trước nếu cột thứ nhất
  trong khoảng 0,8–2,7 triệu m và cột thứ hai 0,1–1 triệu m (VN2000); không phân biệt được thì mặc định Bắc trước và ghi chú.
- Dòng sai trả về `Errors` kèm số dòng, không dừng cả tệp.
- **Chưa hỗ trợ:** `.ntd`.

## Chữ cao độ trong bản vẽ (`TextElevation`, nguồn `ChuCaoDo`)

Chốt theo tệp mẫu của Yan (14/12/2026): 702 MTEXT trên layer `C-TOPO-MINR`/`C-TOPO-MAJR` (nhãn đường đồng mức Civil 3D đã phá
khối, cách 0,5 m / 2,5 m), nội dung chỉ là số `853.00`, căn giữa, Z điểm chèn = cao độ. Quy tắc:
- Vị trí: TEXT căn trái dưới → Position, căn khác → AlignmentPoint; MTEXT → Location.
- Cao độ = số ghi trên chữ (bỏ mã định dạng MTEXT; nhận tiền tố Z/H/CĐ/Cao độ, hậu tố m, dấu phẩy thập phân). Chữ khác
  ("D300", "i=2%", "Km1+200") bị bỏ qua. Z điểm chèn khác số ghi → dùng số ghi, có ghi chú.
- Nguồn `ChuCaoDo` dùng được cho YT_KS_SOATDIEM, YT_KS_TAOMAT, YT_KS_BANGTOADO; YT_KS_CHUDIEM tạo COGO point.
- Nhãn đồng mức chỉ cho điểm dọc đường đồng mức: soát đột biến có thể báo nhiều cảnh báo hơn bình thường.

## Soát điểm (`PointChecker`)

| Loại | Mức | Điều kiện |
|---|---|---|
| Trùng tên | Lỗi | Tên trùng (không phân biệt hoa thường) |
| Trùng vị trí | Cảnh báo | Cách nhau ≤ `DuplicateTolerance` (0,01 m), chênh cao ≤ `DuplicateZTolerance` (0,005 m) |
| Trùng vị trí, khác cao độ | Lỗi | Như trên nhưng chênh cao lớn hơn |
| Cao độ trống | Lỗi | Z = 0 hoặc Z ≤ −999 (`FlagEmptyElevation`) |
| Ngoài khoảng cao độ | Lỗi | Z ngoài [`ZMin`, `ZMax`] người dùng nhập |
| Cao độ đột biến | Cảnh báo | \|Z − trung vị Z của k = 8 điểm gần nhất\| > `SpikeThreshold` (mặc định gợi ý 1,0 m) |

`SpikeThreshold` là tham số kiểm tra dữ liệu, không phải ngưỡng tiêu chuẩn.

## Lưới ô vuông (`GridVolumeCalculator`)

- Lưới phủ hình bao ranh giới; `SnapOrigin` bắt gốc về bội số cạnh ô. Tối đa 250 000 ô. Tên ô theo bảng mẫu: `H<hàng>:C<cột>`, H1 là hàng trên cùng (phía Bắc), C1 cột trái (phía Tây).
- Ô được tính khi phần giao với ranh giới > 0 (cắt Sutherland–Hodgman; ranh giới lõm vẫn đúng diện tích).
- **Đa giác ô:** mỗi ô lấy đa giác đã cắt theo ranh (bỏ đỉnh trùng/thẳng hàng), đỉnh xếp theo chiều kim đồng hồ từ góc trên trái;
  cao độ tự nhiên/thiết kế lấy tại từng đỉnh (đỉnh trên ranh lấy cao độ thật tại điểm đó). Phần đắp/đào chia theo đường h = 0
  (nội suy tuyến tính trên cạnh). Ô có mọi h = 0 xếp vào phần đắp với V = 0 (như bảng mẫu).
- **TamGiac là mặc định** (Yan giao chọn cách tối ưu, 2026-12-14): chính xác với mặt h tuyến tính trong từng tam giác, S đắp/S đào cũng tính chính xác theo tam giác; hội tụ về Volume Surface khi ô nhỏ dần. Thử trên dữ liệu thật (9,8 ha, ô 10 m) so với lưới 1 m: TamGiac và DaGiac lệch ≤ 0,25 %, OVuong đến 0,5 % (ô 20 m: 1,4 %).
- **DaGiac** (cách tính tay theo bảng mẫu): V_phần = S_phần × trung bình h các đỉnh của phần (kể cả điểm h = 0 trên đường 0).
- **Ô GHÉP**: thủ công qua `ManualMerges` ("H3:C12>H3:C11", hai ô kề cạnh, làm trước); tự động (`MergeBelowPercent`, mặc định 33,33 % = 1/3 ô theo Yan): ô lẻ có diện tích < tỉ lệ × a² ghép vào ô kề có cạnh chung nằm trong ranh
  (ưu tiên cạnh chung dài, rồi ô lớn). Mỗi ô nhận tối đa 1 ô lẻ; đa giác ghép = ranh cắt bởi hình chữ nhật 2 ô.
- **OVuong** (giáo trình thi công đất): ô cùng dấu V = a²·Σh/4; ô chuyển tiếp V_đắp = a²(Σh⁺)²/(4Σ|h|), V_đào = a²(Σ|h⁻|)²/(4Σ|h|).
  Ô lẻ nhân tỉ lệ diện tích, dùng h 4 góc của ô đầy.
- **TamGiac:** chia ô theo đường chéo dưới trái – trên phải thành 2 tam giác, h tuyến tính, tách chính xác phần đào/đắp;
  ô lẻ cắt tam giác bằng ranh giới rồi tính trên phần giao.
- Góc ô ngoài phạm vi mặt → ô `ThieuCaoDo`, không tính, có ghi chú.
- Vẽ (nếu `DrawGrid`): layer `<prefix>_LUOI` (lưới), `<prefix>_CAODO` (tại nút: trên phải Z thiết kế, dưới phải Z tự nhiên,
  trên trái h), `<prefix>_KHOILUONG` (tên ô, Đào/Đắp). Chữ dùng kiểu chữ `YT_Arial` (Arial TrueType, hiện đúng tiếng Việt).
- S đắp/S đào luôn chia theo đường h = 0; với OVuong/TamGiac, CĐ TB = V / S.
- Excel theo bảng mẫu "bang thong ke khoi luong san nen.xlsx" (2026-12-14): sheet tên khu (`AreaName`), dòng 1 gộp
  "BẢNG THỐNG KÊ CHI TIẾT: <tên>" (cỡ 20 đậm); dòng 2–4 tiêu đề gộp: Ô LƯỚI (Tên ô, Loại ô) · CAO ĐỘ ĐỈNH Ô (Đỉnh 1..n × CDTN/CDTK,
  n = max(5, số đỉnh lớn nhất)) · S Đắp (M2), CĐ TB ĐẮP (M), V Đắp (M3), S Đào, CĐ TB Đào, V Đào · GHI CHÚ (Ô Đào, Ô Đắp = "k Đỉnh"
  của phần đào/đắp). Loại ô "Ô ĐƠN"/"Ô GHÉP". Số làm tròn 2 chữ số; viền ngoài nét liền, trong nét chấm; Times New Roman.
  Cuối bảng: dòng trống, "TỔNG", rồi S Đắp/V Đắp/S Đào/V Đào = `SUM(...)` ở cột B (kèm giá trị tính sẵn).
  In A4 ngang vừa 1 trang ngang, lặp 4 dòng tiêu đề, số trang ở chân trang.

## Độ dốc (`SlopeChecker`)

Độ dốc ô = |gradient trung bình| từ 4 góc: gx = ((z2+z3)−(z1+z4))/2a, gy = ((z3+z4)−(z1+z2))/2a, i = √(gx²+gy²)·100 %.
Hướng dốc xuống tính theo phương vị từ Bắc. Vi phạm: i < min hoặc i > max.

## Việc còn mở

1. Bộ đọc `.dwg` (block/text cao độ) và `.ntd` khi có tệp mẫu.
2. Mẫu bảng khối lượng san nền theo mẫu nộp của Yan.
3. Nghiệm thu thật trên Civil 3D 2026 theo `docs/CHECKLIST_GD1.md`; 2025 trên máy khác.
4. Đối chiếu giá trị `sn.doc_san_nen_toi_thieu` (QCVN 07:2023/BXD và Sửa đổi 1:2025) trước khi dùng làm ngưỡng mặc định.
