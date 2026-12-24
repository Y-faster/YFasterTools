# Checklist nghiệm thu Thoát nước P1 (bộ môn Thoát nước, Civil 3D 2026)

Ba lệnh: `YT_TN_QAQC` (soát mạng cống), `YT_TN_THONGKE` (thống kê cống, giếng, hào), `YT_TN_GIENG` (đánh số giếng).
Đặc tả: `docs/specs/TN-dac-ta.md`.

**Cài bản thử:** tab Actions của repo → lần chạy `civil3d` mới nhất của nhánh Thoát nước → tải artifact `YFaster-civil3d`,
giải nén, đóng Civil 3D, bấm đúp `install.cmd` (cài vào `C:\Program Files\Autodesk\ApplicationPlugins`, máy sẽ hỏi quyền quản trị).

**Giao diện (quy tắc chung):** các hộp thoại Thoát nước KHÔNG modal: để mở hộp thoại, vẫn bấm, kéo, sửa được trên bản vẽ, rồi bấm
chạy lại trong hộp thoại. Bảng kết quả cũng không modal. Xuất Excel có thanh tiến trình, báo xong và hỏi mở tệp.

**Chuẩn bị:**
- 1 bản vẽ Civil 3D của dự án thật có ít nhất 1 Pipe Network thoát nước mưa (≥ 10 cống, có ít nhất 1 giếng nhận 2 cống vào),
  1 mặt đất (TIN, ví dụ mặt thiết kế đường) và 1 Alignment chạy dọc tuyến cống. Lưu bản sao để thử, không thử trên bản gốc.
- **Ngưỡng TCVN 7957:2023:** tool KHÔNG tự điền số. Bộ môn tra tiêu chuẩn, nhập vào tệp ghi đè (bước 2) các mục:
  `tn.doc_toi_thieu_d<mm>` (độ dốc tối thiểu ‰ theo D), `tn.kc_gieng_tham_toi_da_d<mm>` (khoảng cách giếng tối đa, m),
  `tn.do_sau_chon_duoi_duong`, `tn.do_sau_chon_via_he` (m, tới đỉnh ống). Ghi `"status": "DaDoiChieu"` và `"verifiedBy": "<tên>, <ngày>"`
  khi đã đối chiếu toàn văn. Có thể thêm đường kính bất kỳ, ví dụ `tn.doc_toi_thieu_d1200`.

| # | Bước | Kết quả mong đợi | Đạt/Không | Ghi chú |
|---|---|---|---|---|
| 1 | Mở Civil 3D, tab **YT Civil 3D** | Panel **Thoát nước** có 3 nút: Soát mạng cống, Thống kê cống, giếng, Đánh số giếng | | |
| 2 | `YT_TN_QAQC` → bấm **Mở tệp ngưỡng...** | Mở `%LOCALAPPDATA%\YFaster\standards.override.json` (tự tạo nếu chưa có, gồm các mục `tn.*` giá trị `null`). Nhập giá trị đã tra, lưu, đóng form | | |
| 3 | Chạy lại `YT_TN_QAQC` | Bảng "Ngưỡng TCVN 7957 đang dùng" hiện đúng giá trị vừa nhập (không cần khởi động lại Civil 3D). Mục để `null` hiện "chưa nhập" | | |
| 4 | Chọn mọi mạng, mặt đất = mặt thiết kế đường, "Dưới đường xe chạy", bật hết trừ "nối theo đỉnh" → **Kiểm tra** | Bảng lỗi/cảnh báo: Mức, Loại, Tên, Giá trị, Ngưỡng, Nội dung. Lỗi xếp trước cảnh báo. Chân bảng ghi số lỗi và ghi chú (mục ngưỡng chưa nhập, tra ngưỡng gần nhất) | | |
| 5 | Đối chiếu độ dốc (‰) 3 cống với Pipe Properties. Độ sâu chôn: gán **Reference Surface** của cống = mặt chọn trong tool, lấy mẫu 1 m | Độ dốc khớp. Độ sâu chôn: dòng lỗi có thêm "Civil 3D Minimum Cover: x m"; `YT_TN_THONGKE` có cột **Chôn min / Chôn min C3D / Lệch**, lệch thường vài mm–vài cm (tool lấy mẫu theo bước, Civil 3D dọc toàn ống). Cả hai tính tới **đỉnh ngoài ống**. Mặt khác nhau thì chân bảng có ghi chú | | |
| 6 | Nhấp đúp 1 dòng lỗi | Màn hình phóng tới cống/giếng tương ứng | | |
| 7 | Sửa 1 cống: kéo đáy đầu hạ lưu cao hơn thượng lưu, đặt Flow Direction = Start to End | Chạy lại: báo "Dốc ngược chiều chảy" (Lỗi) cho cống đó | | |
| 8 | Mạng mưa (Nối đỉnh): ở giếng có cống vào nhỏ và cống ra lớn, nâng cống ra cho đỉnh trong cống ra cao hơn đỉnh cống vào; rồi thử giếng như M26 (hai cống vào khác cỡ, cống ra thấp hơn) | Báo lỗi "Nối đỉnh: đỉnh trong cống ra … cao hơn đỉnh cống vào …" ở ca thứ nhất; M26 KHÔNG còn cảnh báo (hai cống vào không so với nhau). Mạng nước thải chọn "Nối đáy" thì so theo đáy. Chân bảng ghi cách nối từng mạng và giật cấp lớn nhất | | |
| 9 | Kéo 1 giếng xa ra để đoạn cống dài hơn ngưỡng khoảng cách giếng | Báo "Khoảng cách giếng vượt" kèm chiều dài tâm–tâm | | |
| 10 | Chạy lại với "Dưới vỉa hè" và với ô "Nhập tay" = 0,5 | Ngưỡng độ sâu chôn đổi theo; ghi chú "nhập tay" khi dùng ô nhập | | |
| 11 | Chạy với mặt đất = "(Cao độ nắp giếng hai đầu)" | Độ sâu chôn tính theo cao độ nắp giếng; ghi chú nói rõ nguồn cao độ | | |
| 12 | `YT_TN_THONGKE`: mọi mạng, mặt tự nhiên, b = 0,3, đệm 0,1, m = 0,5 → **Thống kê** | Bảng cống: giếng đầu → cuối đúng chiều chảy, D, L, i, cao độ đáy/đất, độ sâu, B hào, V đào/đệm/ống/đắp trả. Chân bảng có tổng theo cỡ | | |
| 13 | So tổng chiều dài theo cỡ với bảng Parts List / Table của Civil 3D | Khớp (tool dùng chiều dài bằng thân cống, không tính phần trong giếng) | | |
| 14 | Kiểm tra tay V đào của 1 cống ngắn: (B·H + m·H²) trung bình hai đầu × L | Sai khác nhỏ (tool lấy mẫu đất mỗi 5 m nên chính xác hơn trung bình hai đầu khi địa hình gãy) | | |
| 15 | Bảng kết quả có 3 thẻ **Cống / Giếng / Tổng hợp**. Thẻ Giếng: CĐ tự nhiên, cống ra, cống vào 1–3 (D, CĐ đáy) đúng với mạng lưới; nhấp đúp phóng tới giếng. Thẻ Cống: cột phân đốt (HDPE đốt 6 m; BTCT theo D: D200 2 m, D300–D1000 4 m, D1200–D2000 3 m; đốt lẻ là chiều dài thật) và Style cống. **Xuất Excel...** | Tệp .xlsx 3 sheet CONG, GIENG, TONG HOP; CONG và GIENG có hàng tiêu đề thứ 2 tiếng Anh (tên thuộc tính Civil 3D); TONG HOP có số đốt nguyên/lẻ theo cỡ; tiếng Việt đúng; cột số là số | | |
| 16 | `YT_TN_GIENG`: chọn mạng, Theo lý trình trên tuyến, chọn Alignment, tiền tố G, 2 chữ số, đổi tên cống mẫu `{tu}-{den}` → **Xem trước** | Mặc định chỉ lấy giếng nằm trên tuyến (lệch ≤ 1 m, ô đã tích sẵn), không lấy giếng xa tuyến. Bảng tên cũ → mới theo thứ tự lý trình tăng dần; cột Lý trình, Lệch tuyến. Cống nối 2 giếng được đánh số có tên G01-G02... | | |
| 17 | Đổi tiền tố sau khi xem trước, bấm **Áp dụng** | Nút Áp dụng tắt, yêu cầu Xem trước lại (tránh áp dụng phương án cũ) | | |
| 18 | Xem trước lại → **Áp dụng** | Tên giếng/cống trong Prospector và nhãn đổi đúng. `U` một lần: hoàn tác toàn bộ | | |
| 19 | Theo dòng chảy, giếng bắt đầu = giếng đầu tuyến | Đánh số xuôi dòng tới cửa xả; giếng có nhiều cống ra được ghi chú | | |
| 20a | Bấm **Chọn** cạnh ô Tuyến rồi pick Alignment trên mặt bằng; bấm **Chọn** cạnh ô Giếng bắt đầu rồi pick một giếng | Ô Tuyến / Giếng bắt đầu nhận đúng tên (pick giếng mạng khác thì ô Mạng đổi theo), chế độ tự chuyển | | |
| 20b | Sau một lần **Áp dụng** | Ô Số bắt đầu tự chuyển sang số kế tiếp (vd vừa đánh G01–G07 → 8) | | |
| 20c | Theo dòng chảy, tích "Dừng ở giếng đã đánh số lần trước": đánh nhánh chính tới cửa xả, rồi chọn giếng đầu một nhánh phụ chảy vào nhánh chính → Xem trước | Chỉ các giếng của nhánh phụ được đổi tên; dừng ở giếng nhập dòng (giữ tên), ghi chú "Dừng tại giếng …"; cống nối vào giếng nhập dòng đặt tên theo tên hiện có của giếng đó. Bấm **Xóa dấu** → Xem trước lại thì đi tới cửa xả | | |
| 20 | Đặt tiền tố trùng tên một giếng không thuộc lần đánh số (vd đánh số 1 nhánh thành tên đã có ở nhánh khác) | Báo lỗi trùng tên, không đổi gì | | |
| 21 | `YT_DANHMUC` | `catalog.json` có 3 lệnh YT_TN_ với schema đầu vào/đầu ra | | |
| 22 | Mở `YT_TN_QAQC`, KHÔNG đóng hộp thoại: bấm vào bản vẽ, sửa đáy 1 cống trong Civil 3D, quay lại bấm **Kiểm tra** | Thao tác được trên bản vẽ khi hộp thoại đang mở. Kết quả mới thay bảng cũ (không chồng nhiều bảng). Dòng trạng thái dưới hộp thoại ghi số lỗi, cảnh báo | | |
| 23 | Để bảng kết quả mở, nhấp đúp nhiều dòng liên tiếp, xoay/phóng bản vẽ giữa các lần | Phóng đúng đối tượng; bản vẽ vẫn thao tác được | | |
| 24 | Gõ lại `YT_TN_QAQC` khi hộp thoại đang mở | Hộp thoại cũ được đưa lên trước, không mở thêm cái thứ hai | | |
| 25 | Mở 2 bản vẽ: mở `YT_TN_THONGKE` ở bản vẽ A, chuyển sang bản vẽ B rồi bấm **Thống kê** | Báo "Hộp thoại đang làm việc với bản vẽ A...", không chạy nhầm bản vẽ B. Đóng bản vẽ A thì hộp thoại tự đóng | | |
| 26 | Ở bảng thống kê bấm **Xuất Excel...** (mạng lớn càng tốt) | Có thanh tiến trình; xong báo đã xuất, hỏi "Mở tệp ngay?", chọn Có thì Excel mở tệp. Tệp đang mở trong Excel mà ghi đè: báo lỗi rõ ràng, Civil 3D không treo | | |
| 27 | `YT_TN_GIENG`: Xem trước → **Áp dụng**, hộp thoại vẫn mở | Dòng trạng thái báo số đối tượng đã đổi; bảng xem trước xóa, danh sách "Giếng bắt đầu" có tên mới; phải Xem trước lại mới áp dụng tiếp. `U` trên bản vẽ hoàn tác lần áp dụng | | |
| 28 | Máy có chữ hiển thị to (Settings > Accessibility > Text size, hoặc màn hình 125–150 %) | Nhãn, ô nhập không chồng nhau, không bị cắt; thiếu chỗ thì có thanh cuộn | | |

**Câu hỏi cho bộ môn (trả lời kèm checklist):**
1. ĐÃ CHỐT (Yan 23/12): chọn cách nối theo mạng: mưa nối đỉnh (giật cấp đạt), nước thải nối đáy; nối mực nước chờ lệnh thủy lực. Cần tra `tn.chenh_cao_giat_cap_toi_da` (giật cấp tối đa, vượt thì giếng chuyển bậc).
2. Cách tra ngưỡng theo đường kính "mục D lớn nhất ≤ D thực" (ví dụ D350 dùng ngưỡng D300) có phù hợp?
3. Mẫu tên giếng, tên cống của đơn vị? Bảng thống kê cần thêm cột nào (gối cống, mối nối, móng)?
4. Có cần tự nhận cống dưới đường / vỉa hè theo ranh đường (P2) không?

Ghi lỗi: chụp dòng lệnh + mục cuối trong `%LOCALAPPDATA%\YFaster\journal.log`, gửi vào thread Thoát nước.
