# Đặc tả 5 lệnh P1 còn thiếu

Trạng thái (22/12/2026): **chờ Yan duyệt 4 lệnh**, `YT_SN_CAOTK` chuyển P2, chưa viết code.

## Tóm tắt

Đợt này làm 4 lệnh trong 2 PR: Cấp điện và Cấp nước. `YT_SN_CAOTK` chuyển xuống P2 (Yan chốt 22/12/2026). Chưa viết code; còn chờ Yan duyệt 4 lệnh này và trả lời câu hỏi 3 (mẫu bảng thống kê) ở cuối.

| Lệnh | Kết quả người dùng nhận được | Ghi bản vẽ | Phụ thuộc |
| --- | --- | --- | --- |
| `YT_SN_CAOTK` | Chuyển P2, không làm đợt này. Mặt thiết kế (TIN Surface) cho từng lô | Có | Không, chỉ cần `main` |
| `YT_CD_COT` | Cột đèn, cột điện rải theo tuyến, đánh số, bảng tọa độ | Có | Không, chỉ cần `main` |
| `YT_CD_CAP` | Chiều dài cáp có dự phòng, tổng hợp theo loại và tiết diện | Chỉ khi gán loại cáp | Khai báo cột, tủ dùng chung với `YT_CD_COT` |
| `YT_CD_THONGKE` | Bảng cột, đèn, tủ, móng, tiếp địa, công suất | Không | Bộ đếm block của PR 7 |
| `YT_CN_THONGKE` | Bảng ống, phụ kiện, van, trụ cứu hỏa, khối lượng hào | Không | Phần tính hào của PR 6 |

Hai điểm khác với mô tả ngắn trong kế hoạch 11/12:

- **Khoảng cách cột đo trên hàng cột**, không đo trên tim tuyến. Tim cong R = 50 m, cột cách tim 8 m, bước 30 m trên tim: thực tế là 34,8 m ở phía lưng và 25,2 m ở phía bụng.
- **`YT_CD_CAP` và `YT_CD_THONGKE` chạy được cả trên AutoCAD thuần**, vì chỉ cần polyline và block. Nút lệnh vẫn nằm ở panel Cấp điện; trong AutoCAD thuần thì gõ tên lệnh.

## YT\_SN\_CAOTK: tạo mặt thiết kế

**Đã chuyển xuống P2 (Yan chốt 22/12/2026).** Lô san phẳng, mặt thiết kế chung và cao độ dạng chữ hoặc điểm đã có lệnh khác xử lý. Lệnh này chỉ thật sự có ích khi nhiều lô dốc theo hướng riêng. Nội dung dưới đây giữ lại để dùng khi mở P2.

Lệnh tạo TIN Surface thật cho một hoặc nhiều lô đã khai báo bằng `YT_SN_LO`, rồi gán mặt đó làm mặt thiết kế riêng của lô. Hiện lô chỉ nhận mặt có sẵn hoặc cốt san phẳng; mặt dốc phải dựng tay.

### Ba cách tạo mặt

| Cách | Đầu vào | Cách dựng |
| --- | --- | --- |
| Mặt phẳng dốc | 1 điểm có cao độ + độ dốc % + hướng dốc; hoặc 3 điểm có cao độ | Tính cao độ tại đỉnh ranh lô: Z = Z0 + Sx(x − X0) + Sy(y − Y0) |
| Điểm khống chế | COGO point (theo Point Group) hoặc chữ cao độ TEXT/MTEXT theo layer | Nội suy TIN từ các điểm |
| Đường gãy | Feature Line, 3D polyline; dùng riêng hoặc kèm điểm khống chế | Thêm làm breakline, cung tròn chia thành đoạn thẳng |

### Quy tắc xử lý

- Ranh lô làm biên ngoài của mặt. Tên mặc định `TK_<tên lô>`, Surface Style chọn từ template.
- Chạy lại thì cập nhật đúng mặt lệnh đã tạo. Mặt người dùng tự dựng không bị ghi đè; trùng tên thì báo và dừng.
- Lô đang có cốt san phẳng: phải xóa cốt đó khi gán mặt mới, vì cốt san đang được ưu tiên hơn mặt. Lệnh hỏi trước khi làm.
- Phần lô nằm ngoài vùng điểm: **không tự ngoại suy**. Lệnh báo diện tích hở và đánh dấu trên bản vẽ.
- Báo lỗi trước khi dựng: điểm trùng vị trí khác cao độ, hai đường gãy cắt nhau lệch cao độ, điểm cao độ 0 bất thường.
- Sau khi dựng: hiện cao độ nhỏ nhất, lớn nhất, diện tích phủ, nút mở `YT_SN_DOCDOC` và `YT_SN_KHOILUONG`.

**Không làm:** taluy, tường chắn, đường đồng mức thiết kế. Civil 3D đã có Grading và Surface Style cho các việc này.

### Ca kiểm thử chính

| Ca | Kết quả mong đợi |
| --- | --- |
| Z0 = 5,00 tại (0; 0), dốc xuống 0,5% về hướng Đông | Tại x = 100, y = 50: Z = 4,50 |
| 3 điểm (0; 0; 5,00), (100; 0; 4,50), (0; 100; 5,30) | Tại (50; 50): Z = 4,90 |
| 3 điểm thẳng hàng | Báo lỗi, không tạo mặt |
| Điểm khống chế chỉ phủ một phần lô | Tạo mặt, báo diện tích hở |
| Chạy `dryRun` | Có số liệu, bản vẽ không đổi |
| Bấm `U` một lần sau khi tạo cho 3 lô | Mất cả 3 mặt, thiết lập lô trở lại như cũ |

**Rủi ro:** tài liệu API chỉ nêu ví dụ breakline với 3D polyline, không nói rõ Feature Line. Nếu Civil 3D không nhận trực tiếp thì lệnh lấy tọa độ đỉnh. Khi đó sửa Feature Line xong phải chạy lại lệnh, và lệnh sẽ ghi rõ điều này.

## YT\_CN\_THONGKE: thống kê cấp nước

Lệnh đọc mạng cấp nước và xuất một tệp Excel 4 sheet; không sửa bản vẽ.

### Nguồn dữ liệu

Lệnh chỉ đọc Pressure Network của Civil 3D (Yan chốt 22/12/2026): ống từ Pressure Pipe, phụ kiện từ Fitting, van và trụ từ Appurtenance. Không đọc polyline và block 2D.

Người dùng chọn một hoặc nhiều mạng trong bản vẽ; mặc định là mọi mạng.

### Bảng xuất ra

| Sheet | Cột |
| --- | --- |
| ỐNG | STT, mạng, tên, nút đầu, nút cuối, DN, vật liệu, chiều dài, độ sâu chôn nhỏ nhất và lớn nhất |
| PHỤ KIỆN | Loại (tê, cút, côn, nút bịt), cỡ, góc, số lượng |
| THIẾT BỊ | Van, trụ cứu hỏa, đồng hồ: tên, cỡ, X (Bắc), Y (Đông), cao độ |
| TỔNG HỢP | Chiều dài theo DN và vật liệu, số lượng theo loại, khối lượng hào |

### Quy tắc xử lý

- Chiều dài mặc định là 3D giữa tâm hai phụ kiện; có tùy chọn 2D. Bảng ghi rõ cách đo.
- Phụ kiện không nhận ra loại vào nhóm **Chưa phân loại**, không bị bỏ. Người dùng gán loại một lần, lệnh nhớ cho lần sau.
- Khối lượng hào dùng lại phần tính của Thoát nước. Bề rộng, lớp đệm, mái dốc do người dùng nhập, mặc định 0.
- Mạng chưa gán mặt tham chiếu thì để trống độ sâu chôn và khối lượng hào, có ghi chú.
- Lệnh chỉ ghi độ sâu chôn, không kết luận đạt hay không đạt. Việc đó thuộc `YT_CN_QAQC` (P3).

### Ca kiểm thử chính

| Ca | Kết quả mong đợi |
| --- | --- |
| 2 ống DN110 dài 50 m và 70 m, 1 ống DN160 dài 100 m | DN110: 120 m; DN160: 100 m; tổng 220 m |
| Cùng DN, khác vật liệu | Hai dòng riêng |
| 1 tê, 2 cút, 1 phụ kiện lạ | Đủ 4 cái, trong đó 1 cái Chưa phân loại |
| Bản vẽ có hai mạng, chọn một | Chỉ thống kê mạng đã chọn |

**Rủi ro:** các lớp Pressure Network nằm trong `AeccPressurePipesMgd.dll`, project hiện chưa tham chiếu. Tài liệu API có sẵn chiều dài, đường kính và độ phủ, nhưng không thấy thuộc tính vật liệu trực tiếp. Bước đầu tiên của PR này là đọc thử một mạng thật trên Civil 3D 2026 để chốt cách lấy vật liệu.

## Cấp điện: YT\_CD\_COT, YT\_CD\_CAP, YT\_CD\_THONGKE

Ba lệnh dùng chung một bảng khai báo thiết bị: tên block nào là cột, đèn, tủ, kèm công suất, loại móng và tiếp địa. Khai báo một lần, nhập và xuất được bằng Excel. Civil 3D không có đối tượng điện nên cột là block, cáp là polyline.

### YT\_CD\_COT: rải cột theo tuyến

- **Đầu vào:** một hoặc nhiều Alignment, đoạn lý trình, block cột, bước cột, khoảng cách từ tim tới hàng cột.
- **Bố trí:** bên trái, bên phải, hai bên đối xứng, hai bên so le, dải phân cách giữa.
- **Chia bước:** bước cố định và báo chiều dài đoạn lẻ ở cuối (mặc định, Yan chốt 22/12/2026); chia đều không vượt bước nhập là tùy chọn. Trong đường cong nhập được bước riêng.
- **Nút giao:** dùng bộ tìm nút giao của `YT_GT_COC` để ngắt đoạn, khoảng ngắt do người dùng nhập. Cột góc nút đặt tay bằng nút Thêm cột.
- **Đánh số:** theo lý trình, mẫu mặc định `{tuyen}-{ben}{so:00}`. Bên trái và bên phải đánh số riêng, đều bắt đầu từ 01 (Yan chốt 22/12/2026): N1-T01, N1-T02 và N1-P01, N1-P02. Dải phân cách dùng chữ G. Trái, phải tính theo chiều lý trình tăng.
- **Khi tuyến thay đổi:** nút Cập nhật đưa cột về đúng lý trình và khoảng cách. Cột đã dời tay được giữ nguyên và liệt kê để người dùng quyết định.
- **Đầu ra:** block có thuộc tính tên cột, tuyến, lý trình; bảng tọa độ kèm khoảng cách thực tới cột trước.

Lệnh không tính độ rọi, độ chói và không kết luận bước cột đạt chuẩn. Phụ lục A của TCVN 13608:2023 có hướng dẫn bố trí cột; bước cột vẫn lấy từ kết quả tính chiếu sáng.

### YT\_CD\_CAP: chiều dài cáp

Người dùng gán loại cáp, tiết diện, số sợi và ống luồn cho polyline, từng đường hoặc theo layer. Chiều dài tính theo công thức:

```latex
L_{c} = m \left[ L \left(1 + \frac{k}{100}\right) + \sum_{i} n_i \, a_i \right]
```

Trong đó m là số sợi song song, L là chiều dài polyline, k là phần trăm dự phòng. a là chiều dài lên hoặc xuống tại một cột hay tủ; n = 1 ở đầu cáp, n = 2 ở cột trung gian vì cáp vào rồi ra.

- k và a **mặc định 0** (Yan chốt 22/12/2026). Bấm tính khi k hoặc a còn 0 thì hiện hộp thoại cảnh báo, chọn Nhập dự phòng hoặc Tiếp tục với 0. Bảng kết quả ghi rõ chưa tính dự phòng. Khi AI agent gọi thì trả cảnh báo trong kết quả, không mở hộp thoại.
- Đầu cáp cách cột, tủ quá dung sai thì báo hở và không cộng dự phòng tại đó.
- Polyline chồng khít hoặc chưa gán loại được liệt kê riêng, không cộng lẫn vào tổng.
- Đào hào cáp lấy từ polyline trên layer hào riêng. Không suy ra từ cáp, vì nhiều cáp đi chung một hào sẽ bị tính nhiều lần.

### YT\_CD\_THONGKE: thống kê thiết bị

Lệnh khác `YT_DEMBLOCK` ở chỗ đổi tên block thành vật tư: một cột kéo theo đèn, móng, tiếp địa theo bảng khai báo.

| Sheet | Nội dung |
| --- | --- |
| THIẾT BỊ | Cột, đèn, tủ: tên, loại, tuyến, lý trình, X (Bắc), Y (Đông) |
| TỔNG HỢP | Số lượng theo loại; móng, tiếp địa; tổng công suất đặt |
| CÁP | Kết quả của `YT_CD_CAP` theo loại, tiết diện |

Block chưa khai báo hiện ở nhóm **Chưa khai báo**, để người dùng thấy phần bị thiếu.

### Ca kiểm thử chính

| Ca | Kết quả mong đợi |
| --- | --- |
| Đoạn thẳng 200 m, bước 30 m, chia đều | 8 cột, bước thực 28,57 m |
| Đoạn thẳng 200 m, bước 30 m, cố định | 7 cột, còn lẻ 20 m |
| Hai bên so le | Cột phải nằm giữa hai cột trái theo lý trình |
| Cáp 100 m, k = 3%, 2 đầu ở cột, a = 2,5 m | 108,0 m |
| Cáp 120 m qua 5 cột, k = 3%, a = 2,5 m | 143,6 m |
| 20 cột, mỗi cột 1 đèn 100 W | 20 móng, 20 đèn, 2,0 kW |

## Triển khai và nghiệm thu

Viết code sau khi phát hành v0.5, theo thứ tự đang đề xuất: PR 6, PR 9, PR 7, v0.5. Nếu cần sớm hơn, `YT_CD_COT` tách làm trước được vì không chờ PR nào.

| PR | Nội dung | Điều kiện bắt đầu |
| --- | --- | --- |
| Cấp điện | Bảng khai báo thiết bị, rồi `YT_CD_COT`, `YT_CD_CAP`, `YT_CD_THONGKE` | Đặc tả được duyệt, PR 7 đã merge |
| Cấp nước | Đọc thử Pressure Network, rồi `YT_CN_THONGKE` | Đặc tả được duyệt, PR 6 đã merge |

Hai PR chạy song song, đúng giới hạn 2 PR cùng đợi thử.

### Quy tắc chung cho cả 4 lệnh

- Hộp thoại không khóa Civil 3D, dùng khung giao diện chung của PR 9.
- Xuất Excel có thanh tiến trình, báo xong và hỏi mở tệp.
- Thuật toán nằm trong `YFaster.Core`, có test. Mỗi lệnh có dịch vụ chạy không cần hộp thoại để AI agent gọi.
- Lệnh ghi bản vẽ có `dryRun` và hoàn tác bằng một lần `U`.
- Không ghi ngưỡng tiêu chuẩn trong code; không đưa mẫu bảng của đơn vị lên repo public.

### Điều kiện hoàn thành mỗi PR

1. Test lõi đạt, gồm mọi ca trong đặc tả này.
2. Workflow `build` và `civil3d` đều đạt.
3. Agent khác với agent viết code đã review, không còn lỗi nặng.
4. Có checklist thử trên Civil 3D 2026 và Yan báo đạt.

## Câu hỏi cần chốt

Câu nào chưa trả lời thì làm theo cột mặc định.

| # | Câu hỏi | Mặc định nếu chưa trả lời | Ảnh hưởng |
| --- | --- | --- | --- |
| 1 | Mạng cấp nước của đơn vị dựng bằng Pressure Network hay polyline và block 2D? | Đã chốt 22/12: Pressure Network | PR Cấp nước bỏ phần đọc polyline và block 2D |
| 2 | Cao độ thiết kế san nền thường có ở dạng nào: COGO point, chữ, block nút, Feature Line? | Hoãn, hỏi lại khi mở YT\_SN\_CAOTK ở P2 | Vừa: thêm block nút thì thêm một bộ đọc |
| 3 | Có mẫu bảng thống kê cấp nước và cấp điện không? | Dùng các cột trong đặc tả | Vừa: sửa bảng sau khi viết tốn thêm một vòng thử |
| 4 | Bước cột: chia đều hay cố định? | Đã chốt 22/12: bước cố định, báo đoạn lẻ | Nhỏ, đổi được trong hộp thoại |
| 5 | Tên cột theo mẫu nào? | `{tuyen}-{ben}{so:00}`, đã chốt 22/12: tách trái, phải | Nhỏ, đổi được trong hộp thoại |
| 6 | Tỉ lệ dự phòng cáp và chiều dài lên cột, vào tủ đơn vị đang dùng? | Đã chốt 22/12: để 0, có hộp thoại cảnh báo | Nhỏ, người dùng nhập và lệnh nhớ |

## Nguồn tra cứu

Tài liệu API là bản 2021–2022, chưa chạy thử trên Civil 3D 2026. Tiêu chuẩn chỉ xem qua trang tra cứu, chưa đối chiếu toàn văn.

- Breakline: [AddStandardBreaklines](https://help.autodesk.com/cloudhelp/2022/ENU/Civil3D-API/files/html/4baf4825-3813-ddb4-b35f-7cb376440ec5.htm); biên mặt: [Adding a Boundary](https://help.autodesk.com/cloudhelp/2024/ENU/Civil3D-DevGuide/files/GUID-7C32E309-9B54-42A0-A4DC-C6FD592071F2.htm); đường gãy: [FeatureLine](https://help.autodesk.com/cloudhelp/2022/ENU/Civil3D-API/files/html/856470c7-bf8f-2fa4-db5f-d290252f36c0.htm)
- Cấp nước: [PressurePipeNetwork](https://help.autodesk.com/cloudhelp/2021/ENU/Civil3D-API/files/html/7a5f03cb-b622-5fd3-08de-2d1c42deea81.htm), [PressurePipe](https://help.autodesk.com/cloudhelp/2022/ENU/Civil3D-API/files/html/5dba4b48-e43e-607e-0c35-e7ae1b790571.htm), [PressurePart](https://help.autodesk.com/cloudhelp/2022/ENU/Civil3D-API/files/html/ac99ebc3-1f1b-a3d3-1d9c-5faa34f66934.htm)
- Chiếu sáng: [TCVN 13608:2023](https://caselaw.vn/van-ban-phap-luat/462363-tieu-chuan-quoc-gia-tcvn-13608-2023-ve-chieu-sang-nhan-tao-ben-ngoai-cac-cong-trinh-cong-cong-va-ha-tang-ky-thuat-yeu-cau-thiet-ke-nam-2023), trang tra cứu ghi đang có hiệu lực
