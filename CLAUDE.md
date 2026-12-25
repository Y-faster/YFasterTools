# CLAUDE.md

Quy tắc cho AI agent làm việc trong repo YFaster Tools: plugin C# cho AutoCAD và Civil 3D 2024 trở lên, dành cho kỹ sư hạ tầng.
Trả lời, viết tài liệu, chú thích code và mô tả PR bằng tiếng Việt. Danh sách lệnh, cách build và cài đặt: xem `README.md`.

## Quy tắc bắt buộc

- **Repo public.** Không commit bản vẽ, số liệu, tên dự án, mẫu biểu gốc của đơn vị, đường dẫn máy cá nhân hay DLL của Autodesk.
- **Không tự điền số liệu tiêu chuẩn.** Ngưỡng TCVN/QCVN nằm trong `config/standards.vi.json`, để `null` cho đến khi kỹ sư đối chiếu toàn văn. Không ghi ngưỡng trong code. Thiếu ngưỡng thì bỏ bước kiểm tra đó và báo rõ cho người dùng.
- **Chỉ merge vào `main` khi chủ dự án (Yan) đồng ý.**
- **Không đổi `civil3d.yml` để chạy cho `pull_request`.** Workflow này chạy trên máy cá nhân (self-hosted runner); PR từ fork không được chạm tới máy đó.
- Không viết lại chức năng Civil 3D đã có. Giá trị của tool là đầu ra theo mẫu Việt Nam, kiểm tra theo tiêu chuẩn và tự động hóa thao tác lặp.

## Kiến trúc

| Project | Vai trò |
|---|---|
| `YFaster.Core` | Tính toán, DTO, JSON, xuất Excel. netstandard2.0, không gọi API AutoCAD, không dùng package ngoài. Mọi thuật toán nằm ở đây và có test |
| `YFaster.UI` | Form và control WinForms |
| `YFaster.AutoCAD` | Lệnh chạy được trên cả AutoCAD và Civil 3D, Ribbon, `ServiceRunner` |
| `YFaster.Civil3D` | Lệnh cần API Civil 3D |

- Mỗi mảng có thư mục riêng trong từng project (`KhaoSat`, `SanNen`, `GiaoThong`...). Hạn chế sửa tệp dùng chung khi có nhánh khác đang làm song song.
- Lệnh có nghiệp vụ viết thành `CommandService<TIn,TOut>` và chạy qua `ServiceRunner`, để AI agent gọi được mà không cần hộp thoại. Lệnh ghi bản vẽ phải hỗ trợ `dryRun` và hoàn tác bằng một lần `U`.

## Quy ước lệnh và giao diện

- Tên lệnh có tiền tố `YT_` + mã mảng (`KS`, `SN`, `GT`, `TN`, `CN`, `CD`); lệnh CAD không có mã mảng. Tên phải gõ được khi bật Telex/VNI: thêm vào `CommandNameRulesTests`.
- **Hộp thoại không modal:** người dùng chuyển qua lại với bản vẽ được. Ghi bản vẽ từ hộp thoại qua `ExecuteInCommandContextAsync`. Mẫu: `GiaoThongCommands.cs`.
- **Xuất Excel** phải có thanh tiến trình, báo xong và hỏi mở tệp. Dùng `ExcelExport.SaveWithProgress` (YFaster.UI, chạy nền qua `ExportRunner`); `GtExcelExport.SaveWithProgress` là tên cũ, gọi lại hàm này.
- **Không đặt tọa độ cứng cho nhãn và ô nhập.** Dùng `TableLayoutPanel` tự giãn, phần giữa cuộn được, hàng nút luôn hiện ở đáy. Mẫu: `GtFormBase`.
- Đối tượng Civil 3D phải là đối tượng thật (ví dụ cọc là Sample Line), style lấy từ template. Không thay bằng text hay line.
- Quy ước số: X = Bắc, Y = Đông; chênh cao h = thiết kế − tự nhiên, dương là đắp.

## Bẫy đã gặp

- Civil 3D không cho trùng tên Sample Line trong cả bản vẽ. Tên phải kèm tên tuyến.
- Hỏi cao độ mặt có thể nhận về 0 ở vùng ẩn hoặc ngoài biên. Phải loại giá trị ngoài khoảng cao độ của mặt.
- Từ khóa dòng lệnh phải khác nhau ở chữ đầu, nếu không AutoCAD trả nhầm từ khóa.
- WinForms trên .NET 10 báo lỗi WFO1000 với property public của Form: thêm `[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]`.
- AutoCAD/Civil 3D 2026 không nạp bundle trong `%ProgramData%`. Cài vào `%ProgramFiles%\Autodesk\ApplicationPlugins`.

## Build và kiểm thử

```
dotnet test tests/YFaster.Core.Tests    # test lõi, chạy được trên Linux
./build/build.ps1                       # build đủ, test và đóng gói (Windows)
```

- Không có DLL Civil 3D thì `YFaster.Civil3D` **được build rỗng**, chỉ có cảnh báo. Build đạt trên cloud hay ở `build.yml` không chứng minh code Civil 3D biên dịch được: phải xem kết quả workflow `civil3d`, chạy khi push nhánh.
- Agent trên cloud không chạy được AutoCAD. Nói rõ phần nào chưa thử trên phần mềm thật.

## Quy trình cho mỗi đợt

1. Viết đặc tả trong `docs/specs/`, gửi Yan duyệt.
2. Làm trên nhánh riêng, mỗi mảng một PR. Code và test đi cùng nhau.
3. Review độc lập: agent viết code không tự duyệt code của mình. Sửa tối đa 3 vòng, còn lỗi nặng thì báo Yan.
4. Cả `build` và `civil3d` đạt, rồi viết `docs/CHECKLIST_<mảng>.md` để thử trên Civil 3D.
5. Yan hoặc bộ môn thử theo checklist, sửa lỗi, Yan đồng ý thì merge.
6. Cập nhật bảng lệnh trong `README.md` và mục Tiến độ bên dưới.

## Tiến độ (25/12/2026)

- **Đã vào `main`:** nền tảng, Khảo sát, San nền v2, Giao thông đợt 1, Thoát nước P1, Cấp nước (`YT_CN_THONGKE`), CAD trình bày và in ấn (#7), bộ cài đặt, giao diện chung Graphite (#9), hộp thoại không modal cho Khảo sát, San nền, CAD và nhấp đúp bảng kết quả để phóng tới đối tượng (#16).
- **PR đang chờ thử:** Cấp điện (#15), phải gộp `main` và qua test `NoModalYFasterDialogs`.
- **Lệnh ưu tiên P1 chưa làm:** `YT_CD_COT`, `YT_CD_CAP`, `YT_CD_THONGKE`. `YT_SN_CAOTK` chuyển xuống P2 (Yan chốt 22/12). Đặc tả: `docs/specs/GD3-5-lenh-P1-dac-ta.md`, Yan đã duyệt 22/12.
- **Còn nợ:** `YT_GT_CONG` xuất Excel chưa có tiến trình; ComboBox, NumericUpDown, CheckBox chưa tự vẽ theo Graphite; chưa có bản mẫu MCP, template Civil 3D Việt Nam, bản phát hành.

Thứ tự tiếp theo (**đề xuất, Yan chưa duyệt**): #9 và áp quy ước giao diện cho lệnh cũ → phát hành v0.5 → 3 lệnh Cấp điện P1 → bản mẫu MCP → Giao thông đợt 2 (trắc dọc, trắc ngang, khối lượng).
