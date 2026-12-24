# Đặc tả GĐ2 — Thoát nước (Civil 3D), đợt P1

Ba lệnh ưu tiên P1 của mảng Thoát nước theo kế hoạch triển khai: `YT_TN_THONGKE`, `YT_TN_QAQC`, `YT_TN_GIENG`.
Quy tắc chung giữ như `GD0-dac-ta.md` và `GD1-dac-ta.md`: Core `netstandard2.0` không package ngoài, tên lệnh `YT_`
qua `CommandNameRules`, mỗi lệnh có dịch vụ headless `CommandService<TIn,TOut>` (AI agent gọi được), giao diện WinForms.
Mảng này chỉ THÊM tệp; không sửa lệnh của mảng khác.

## Quy ước dữ liệu

- **Đối tượng Civil 3D:** Pipe Network (Pipe, Structure). Đọc từ bản vẽ hiện hành; lọc theo tên mạng (bỏ trống = mọi mạng).
- **Cao độ cống:** Civil 3D lưu `StartPoint`/`EndPoint` là tâm ống. Đáy trong (invert) = Z tâm − chiều cao trong / 2;
  đỉnh ngoài = Z tâm + chiều cao ngoài / 2; đáy ngoài = Z tâm − chiều cao ngoài / 2.
- **Chiều dòng chảy:** theo `FlowDirectionMethod` của cống: `StartToEnd`, `EndToStart` dùng đúng chiều đã đặt;
  `BySlope` (mặc định Civil 3D) lấy đầu có đáy cao hơn làm thượng lưu; `BiDirectional` không kiểm dốc ngược.
- **Độ dốc:** i (‰) = (đáy thượng lưu − đáy hạ lưu) / chiều dài bằng (2D giữa hai đầu thân cống) × 1000.
- **Cao độ mặt đất:** lấy trên một mặt Civil 3D (TIN/Grid) do người dùng chọn, lấy mẫu dọc cống mỗi `SampleStep` m (mặc định 5 m)
  và tại hai đầu. Không chọn mặt thì dùng cao độ nắp giếng (`RimElevation`) ở hai đầu, nội suy tuyến tính.
- **Đơn vị:** bản vẽ tính bằng mét; đường kính hiển thị mm (làm tròn).

## Ngưỡng TCVN 7957 (không tự điền số)

Mọi ngưỡng đọc từ `config/standards.vi.json` (giá trị hiện `null`), ghi đè bằng `%LOCALAPPDATA%\YFaster\standards.override.json`.
Ngưỡng chưa có giá trị thì bước kiểm tra tương ứng bị bỏ qua và kết quả ghi rõ "chưa nhập ngưỡng ...".
Ngưỡng có `status = ChuaDoiChieu` vẫn dùng được nhưng kết quả ghi cảnh báo.

| Nhóm | Mã trong cấu hình | Cách tra theo đường kính D |
|---|---|---|
| Độ dốc tối thiểu (‰) | `tn.doc_toi_thieu_d<mm>` (đã có d300, d400, d600; thêm d200, d500, d800, d1000) | Đúng D; không có thì lấy mục D lớn nhất ≤ D thực (an toàn: dốc lớn hơn). D nhỏ hơn mọi mục → mục nhỏ nhất, có ghi chú |
| Khoảng cách giếng tối đa (m) | `tn.kc_gieng_tham_toi_da_d<mm>` (d300, d600, d1000) | Như trên (an toàn: khoảng cách nhỏ hơn) |
| Độ sâu chôn tối thiểu (m, đến đỉnh ống) | `tn.do_sau_chon_duoi_duong`, `tn.do_sau_chon_via_he` | Người dùng chọn vị trí đặt cống cho cả lần kiểm tra; có thể nhập giá trị tay |

Muốn thêm đường kính chỉ cần thêm mục `tn.doc_toi_thieu_d<mm>` vào tệp ghi đè, không cần sửa code.
Vận tốc tối thiểu/tối đa (`tn.van_toc_*`) cần lưu lượng tính toán, để sang `YT_TN_THUYLUC` (P2).

## Lệnh

| Lệnh | Ghi bản vẽ | Dịch vụ / DTO | Việc làm |
|---|---|---|---|
| `YT_TN_QAQC` | Không | `PipeCheckService` / `PipeCheckInput` → `PipeCheckResult` | Soát mạng cống theo ngưỡng, bảng lỗi, nhấp đúp dòng để phóng tới đối tượng |
| `YT_TN_THONGKE` | Không (chỉ ghi .xlsx khi xuất) | `PipeScheduleService` / `PipeScheduleInput` → `PipeScheduleResult` | Bảng cống, giếng, tổng hợp theo cỡ; khối lượng đào hào ước tính |
| `YT_TN_GIENG` | Có (đổi tên) | `StructureNumberingService` / `StructureNumberingInput` → `StructureNumberingResult` | Đánh số lại giếng theo tuyến hoặc theo dòng chảy, tùy chọn đổi tên cống theo giếng |

### YT_TN_QAQC — các bước kiểm tra

| Mã | Mức | Điều kiện |
|---|---|---|
| `DocNhoHonToiThieu` | Lỗi | i < i_min(D) |
| `DocNguoc` / `DocBang` | Lỗi | Chiều đặt StartToEnd/EndToStart mà đáy hạ lưu ≥ đáy thượng lưu; BySlope mà hai đầu bằng nhau |
| `DoSauChonThieu` | Lỗi | Đất − đỉnh ngoài ống < độ sâu chôn tối thiểu, tại bất kỳ điểm lấy mẫu |
| `KhoangCachGiengVuot` | Lỗi | Chiều dài tâm–tâm giếng > khoảng cách tối đa(D) |
| `DayCongRaCaoHon` | Lỗi | Tại giếng: đáy cống ra > đáy thấp nhất của cống vào + dung sai |
| `DayGiengCaoHon` | Lỗi | Đáy giếng (Sump) > đáy thấp nhất của cống nối vào giếng + dung sai |
| `CongRaNhoHon` | Cảnh báo | Tại giếng: D cống ra < D lớn nhất của cống vào |
| `DayCongNhoThapHon` | Cảnh báo | Tại giếng: đáy cống nhỏ thấp hơn đáy cống lớn hơn nó (quá dung sai) |
| `NoiDinhSai` | Cảnh báo (tùy chọn, mặc định tắt) | Đỉnh trong cống ra cao hơn đỉnh trong thấp nhất của cống vào (nối theo đỉnh cống) |
| `NhieuCongRa` | Cảnh báo | Giếng có hơn một cống ra |
| `CongHo` | Cảnh báo | Đầu cống không nối giếng |
| `ThieuCaoDoDat` | Cảnh báo | Không lấy được cao độ đất (ngoài mặt, giếng không có cao độ nắp) |

Dung sai đáy mặc định 5 mm (`InvertTolerance`). Bảng kết quả có cột X, Y; nhấp đúp dòng để phóng tới cống/giếng.

### YT_TN_THONGKE — bảng và khối lượng hào

- Sheet `CONG`: mạng, tên, giếng đầu → giếng cuối (theo dòng chảy), cỡ (PartSizeName), vật liệu, D, L, i, cao độ đáy, đất,
  độ sâu đào, bề rộng đáy hào, V đào, V đệm, V ống chiếm chỗ, V đắp trả.
- Sheet `GIENG`: mạng, tên, loại, X (Bắc), Y (Đông), cao độ nắp, đáy, chiều sâu, số cống nối.
- Sheet `TONG HOP`: tổng chiều dài theo cỡ cống + vật liệu; số giếng theo loại; tổng khối lượng hào.
- **Hào (ước tính, tham số do người dùng nhập, mặc định 0):** đáy hào = đáy ngoài ống − lớp đệm; bề rộng đáy
  B = đường kính ngoài + 2 × b (mở rộng mỗi bên); mặt cắt A(H) = B·H + m·H² (m = hệ số mái, 0 = vách đứng);
  V đào = tích phân hình thang theo các điểm lấy mẫu; V đệm = B × đệm × L; V ống = diện tích ngoài × L;
  V đắp trả = V đào − V đệm − V ống. Chưa trừ phần hố móng giếng, chưa tính gia cố vách.

### YT_TN_GIENG — đánh số giếng

- **Theo tuyến:** sắp giếng theo lý trình hình chiếu lên Alignment chọn; tùy chọn bỏ giếng cách tuyến > `MaxOffset`.
- **Theo dòng chảy:** đi từ giếng bắt đầu theo cống ra (xuôi dòng) tới cửa xả; gặp nhiều cống ra thì đi cống đầu tiên và ghi chú
  (nhánh đánh số ở lần chạy sau).
- Tên = `Prefix` + số (đủ `Digits` chữ số, bắt đầu `StartNumber`, bước `Step`) + `Suffix`. Mặc định bỏ qua Null Structure.
- Tùy chọn đổi tên cống nối hai giếng đã đánh số theo mẫu `PipeTemplate` (mặc định `{tu}-{den}`, ví dụ `G01-G02`; muốn tiền tố thì nhập `C{tu}-{den}`).
- Trùng tên với giếng/cống không thuộc lần đánh số → báo lỗi, không đổi gì. Đổi tên 2 bước (tên tạm rồi tên mới) để
  tránh xung đột hoán đổi. Toàn bộ trong một Transaction, Ctrl+Z hoàn tác một lần.
- Form có nút **Xem trước** (chạy dịch vụ ở chế độ dry-run) trước khi **Áp dụng**.

## Câu hỏi cần bộ môn Thoát nước xác nhận

1. Cách nối cống tại giếng đơn vị dùng: nối theo đỉnh cống hay theo mực nước? (hiện chỉ cảnh báo khi bật tùy chọn nối đỉnh)
2. Nhóm đường kính cho khoảng cách giếng tối đa và độ dốc tối thiểu: cách tra "mục D lớn nhất ≤ D thực" có phù hợp?
3. Vị trí cống (dưới đường / vỉa hè) chọn chung cho cả lần kiểm tra là đủ cho P1? (P2 có thể tự nhận theo polyline ranh đường)
4. Mẫu tên giếng, tên cống của đơn vị (ví dụ `G1`, `HG01`, `C G1-G2`)?
5. Bảng thống kê cống cần thêm cột nào theo mẫu đơn vị (gối cống, mối nối, móng cống)?

## Cập nhật 23/12 (Yan duyệt): kiểm tra nối cống theo cách nối từng mạng
- `PipeCheckInput.JoinMethods`: mỗi mạng một cách nối `NoiDinh` / `NoiDay` / `KhongKiem`; mạng không có trong danh sách đoán theo tên ("thải", "XLNT", "sewer" → nối đáy, còn lại nối đỉnh). Form nhớ lựa chọn theo tên mạng (`%LOCALAPPDATA%\YFaster\tn-noi-cong.json`).
- Nối đỉnh: LỖI khi đỉnh trong cống ra > đỉnh trong cống vào thấp nhất + dung sai. Nối đáy: so theo đáy. Cống ra thấp hơn = giật cấp (đạt); cảnh báo khi chênh > `tn.chenh_cao_giat_cap_toi_da` (null = chỉ ghi chú giật cấp lớn nhất).
- Bỏ quy tắc "đáy cống nhỏ thấp hơn cống lớn" (so cả hai cống cùng chảy vào, gây hiểu lầm ở mạng mưa nối đỉnh) và ô "cảnh báo nối đỉnh".
- Luôn kiểm: đáy cống ra cao hơn đáy cống vào thấp nhất (lỗi dòng chảy), đáy giếng cao hơn đáy cống.
- Nối ngang mực nước: chờ YT_TN_THUYLUC (cần chiều sâu dòng chảy).

### Cập nhật 23/12 (chiều): bảng thống kê theo mẫu Yan duyệt

- YT_TN_THONGKE: bảng kết quả có 3 thẻ Cống / Giếng / Tổng hợp (như 3 sheet Excel).
- Sheet CONG và GIENG có hàng tiêu đề thứ 2 = tên thuộc tính gốc Civil 3D (trống = tool tự tính).
- CONG thêm cột phân đốt (chiều dài đốt, số đốt nguyên, đốt lẻ, tổng số đốt) và Style cống ở cột cuối.
  - Quy tắc (`PipeScheduleInput.SegmentRules`, null = mặc định): HDPE đốt 6 m; BTCT theo D (catalogue nhà sản xuất: D200 2 m; D300–D1000 4 m; D1200–D2000 3 m); đốt lẻ = chiều dài thật, cắt tại công trình.
  - L = chiều dài thân cống theo rule "Set pipe end location" của Civil 3D (thường Structure inner wall).
  - Vật liệu nhận theo từ khóa trong Vật liệu rồi Tên cỡ (HDPE/PVC/nhựa; BTCT/bê tông/concrete/RCP); không nhận ra thì để trống và ghi chú.
- GIENG thêm CĐ tự nhiên (mặt chọn cho độ sâu đào, tại tâm giếng), cống ra và cống vào 1–3 (D, CĐ đáy; vào xếp D giảm dần), Style giếng, Ghi chú (cống vào thứ 4 trở đi, cống ra thêm).
- YT_TN_GIENG: MaxOffset mặc định 1 m (chỉ giếng nằm trên tuyến).
