# YFaster Tools

Bộ công cụ **mã nguồn mở (MIT)** cho **AutoCAD và Civil 3D 2024 trở lên**, dành cho kỹ sư hạ tầng kỹ thuật,
giao thông, cấp thoát nước, điện, PCCC và kiến trúc. Plugin tạo 2 tab trên Ribbon: **YT CAD** (dùng chung,
có cả trong AutoCAD thuần) và **YT Civil 3D** (chỉ khi chạy trong Civil 3D, đứng trước), mỗi chuyên ngành một panel.
Giao diện **WinForms** (mở được bằng Visual Studio Designer), theme sáng/tối theo `COLORTHEME` của AutoCAD.

> Trạng thái: **v0.3.0, GĐ1 – Khảo sát, San nền** (đặc tả `docs/specs/GD1-dac-ta.md`, nghiệm thu `docs/CHECKLIST_GD1.md`). Biên dịch được cho cả 3 dòng phiên bản, có unit test cho phần lõi.
> Nhóm lệnh Civil 3D được biên dịch trên self-hosted runner (máy có Civil 3D). Nghiệm thu thật theo
> `docs/CHECKLIST_GD0.md`; điểm còn phải kiểm chứng xem `docs/ASSUMPTIONS.md`.

## Phiên bản hỗ trợ

| AutoCAD / Civil 3D | Mã phiên bản | .NET | Target build | Thư mục trong bundle |
|---|---|---|---|---|
| 2024 | R24.3 | .NET Framework 4.8 | `net48` | `Contents/Windows/R24` |
| 2025, 2026 | R25.0, R25.1 | .NET 8 | `net8.0-windows` | `Contents/Windows/R25` |
| 2027 | R26.0 | .NET 10 | `net10.0-windows` | `Contents/Windows/R26` |

## Cấu trúc

```
YFaster.sln
├─ src/
│  ├─ YFaster.Core      netstandard2.0. Lõi nghiệp vụ, KHÔNG phụ thuộc AutoCAD -> unit test được.
│  │                    Bố cục Ribbon, JSON, lớp dịch vụ headless, danh mục lệnh, cấu hình ngưỡng tiêu chuẩn
│  ├─ YFaster.UI        WinForms dùng chung: ThemeHelper, YTFormBase, ResultGrid, TableResultForm, AboutForm, IconFactory
│  ├─ YFaster.AutoCAD   Plugin chính: IExtensionApplication, Ribbon 2 tab, ServiceRunner, nhật ký thao tác, lệnh AutoCAD
│  └─ YFaster.Civil3D   Lệnh riêng Civil 3D (tham chiếu YFaster.AutoCAD), chỉ nạp khi đang chạy trong Civil 3D
├─ tests/YFaster.Core.Tests   xUnit
├─ config/standards.vi.json   Ngưỡng tiêu chuẩn (TCVN/QCVN), hiện mọi giá trị = null, "ChuaDoiChieu"
├─ bundle/PackageContents.xml Autoloader
├─ build/build.ps1            Build + test + đóng gói + cài đặt
├─ .github/workflows/         build.yml (máy GitHub, cả PR) và civil3d.yml (self-hosted, có Civil 3D)
├─ lib/Civil3D/               Nơi đặt DLL Civil 3D để build (không commit)
└─ docs/                      ASSUMPTIONS.md, SELF_HOSTED_RUNNER.md, CHECKLIST_GD0.md, specs/
```

## Lệnh có sẵn

| Lệnh | Tab / Panel | Chức năng |
|---|---|---|
| `YT_KS_NHAPDIEM` | YT Civil 3D / Khảo sát | Nhập điểm đo TXT/CSV (tự nhận cột, X = Bắc), soát lỗi, tạo COGO point + Point Group |
| `YT_KS_CHUDIEM` | YT Civil 3D / Khảo sát | Chữ cao độ (TEXT/MTEXT) trong bản vẽ thành COGO point |
| `YT_KS_SOATDIEM` | YT Civil 3D / Khảo sát | Soát điểm: trùng tên/vị trí, cao độ trống, ngoài khoảng, đột biến |
| `YT_KS_TAOMAT` | YT Civil 3D / Khảo sát | Dựng TinSurface từ tệp hoặc COGO point, bỏ điểm trống/trùng |
| `YT_KS_BANGTOADO` | YT Civil 3D / Khảo sát | Bảng tọa độ X (Bắc) / Y (Đông) / Z, xuất Excel |
| `YT_SN_QUANLY` | YT Civil 3D / San nền | Bảng điều khiển San nền neo cạnh màn hình: lô, lưới, tính khối lượng, bảng, Excel, chèn bảng CAD |
| `YT_SN_LO` | YT Civil 3D / San nền | Thêm/sửa/xóa lô (ranh, mặt thiết kế chung/riêng hoặc cốt san phẳng), lưu trong bản vẽ |
| `YT_SN_LUOI` | YT Civil 3D / San nền | Lưới chung: mặt TN/TK, cạnh ô, góc xoay (tự động theo lô, nhập tay, theo 2 điểm), gốc; vẽ lưới cắt theo ranh lô |
| `YT_SN_KHOILUONG` | YT Civil 3D / San nền | Khối lượng nhiều lô trên lưới chung: block ô (khối lượng ròng, đào đỏ/đắp vàng), block nút, xóa kết quả cũ, bảng tổng hợp theo lô và theo cột lưới, Excel nhiều sheet |
| `YT_SN_TINHLAI` | YT Civil 3D / San nền | Tính lại và vẽ lại các lô đã tính khi mặt TN/TK thay đổi |
| `YT_SN_PHANCACH` | YT Civil 3D / San nền | Đường phân cách đào đắp (h = 0) theo từng lô, lưới mịn tùy chọn, layer YT_SN_PHANCACH |
| `YT_SN_XOALO` | YT Civil 3D / San nền | Xóa kết quả tool đã vẽ theo lô và theo loại (lưới, block ô, block nút, viền ô ghép, đường phân cách) |
| `YT_SN_GOPO` | YT Civil 3D / San nền | Gộp ô lẻ vào ô kề cạnh bằng cách chọn block trên bản vẽ (hoặc bỏ ghép), tính lại lô |
| `YT_SN_HIENTHI` | YT Civil 3D / San nền | Đổi tỉ lệ block ô/nút, màu chữ ô đào/đắp, màu layer cao độ nút cho block đã vẽ, không cần tính lại |
| `YT_SN_NHANLO` | YT Civil 3D / San nền | Nhãn cao độ điểm trên ranh lô bằng MLEADER kéo được (mặc định), block nút hoặc không ghi; vẽ lại giữ vị trí nhãn đã kéo |
| `YT_SN_CANBANG` | YT Civil 3D / San nền | Cân bằng đào đắp: tìm cốt san phẳng hoặc độ nâng mặt TK, hệ số dùng lại và đầm nén do người dùng nhập, lưu cốt vào lô |
| `YT_SN_TOMAU` | YT Civil 3D / San nền | Tô màu (hatch) ô theo chiều cao đào đắp trung bình, kèm chú giải |
| `YT_SN_BIENMAT` | YT Civil 3D / San nền | Vẽ biên ngoài mặt thiết kế thành polyline, tùy chọn tạo lô theo biên |
| `YT_SN_KLNHANH` | YT Civil 3D / San nền | Cách làm v1: một ranh, lưới thẳng, mặt thiết kế hoặc mặt phẳng nghiêng, không lưu lô |
| `YT_SN_DOCDOC` | YT Civil 3D / San nền | Độ dốc mặt thiết kế theo ô, báo ô nhỏ hơn tối thiểu / lớn hơn tối đa |
| `YT_DIENTICH` | YT CAD / Thống kê | Tổng diện tích đường khép kín, hatch, region theo layer |
| `YT_C3D_TUYEN` | YT Civil 3D / Giao thông | Danh sách Alignment: lý trình đầu/cuối dạng `Km1+234.56`, chiều dài |
| `YT_GT_COC` | YT Civil 3D / Giao thông | Rải cọc Km/H/TĐ-NĐ-P-NC-TC/chi tiết/bổ sung thành Sample Line Civil 3D (style, label style từ template) cho nhiều tuyến một lần; chọn tuyến trên màn hình, hiện tuyến chưa rải |
| `YT_GT_BANGCOC` | YT Civil 3D / Giao thông | Xuất bảng tọa độ cọc + cao độ TN/TK từ Sample Line đã chốt của nhiều tuyến: Excel sheet TỔNG HỢP + mỗi tuyến một sheet |
| `YT_GT_CONG` | YT Civil 3D / Giao thông | Bảng yếu tố cong: α, R, chuyển tiếp, T, P, K, lý trình TĐ/P/TC/đỉnh, tọa độ đỉnh, Excel |
| `YT_CN_THONGKE` | YT Civil 3D / Cấp nước | Thống kê Pressure Network: ống theo DN và vật liệu, phụ kiện, van, trụ cứu hỏa, đồng hồ, khối lượng hào; Excel 4 sheet |
| `YT_CD_COT` | YT Civil 3D / Cấp điện | Rải cột đèn, cột điện theo Alignment (một bên, đối xứng, so le, dải phân cách), ngắt tại nút giao, đánh số, cập nhật khi tuyến đổi, bảng tọa độ Excel |
| `YT_CD_CAP` | YT Civil 3D / Cấp điện | Chiều dài cáp từ polyline có dự phòng và đoạn lên xuống cột, tủ; tổng hợp theo loại, tiết diện, ống luồn, hào. Chạy được trên AutoCAD |
| `YT_CD_GANCAP` | YT Civil 3D / Cấp điện | Gán hoặc xóa loại cáp riêng cho các đường được chọn |
| `YT_CD_THONGKE` | YT Civil 3D / Cấp điện | Thống kê cột, đèn, tủ, móng, tiếp địa, công suất theo khai báo block, kèm bảng cáp. Chạy được trên AutoCAD |
| `YT_TONGDAI` | YT CAD / Thống kê | Thống kê tổng chiều dài Line/Arc/Circle/Polyline/Spline/Ellipse theo layer. Xuất Excel |
| `YT_DEMBLOCK` | YT CAD / Thống kê | Đếm block theo tên, layer và thuộc tính, xuất Excel |
| `YT_KHUNGTEN` | YT CAD / In ấn | Sửa khung tên hàng loạt trên bảng hoặc qua Excel: thuộc tính block và chữ TEXT/MTEXT gõ đè lên ô của khung XREF |
| `YT_KHUNGTEN_MAU` | YT CAD / In ấn | Khai báo vị trí các ô chữ của khung tên XREF, làm một lần cho mỗi loại khung |
| `YT_IN_PDF` | YT CAD / In ấn | In PDF hàng loạt theo layout hoặc theo khung tên (nhiều khung trên một layout), đặt tên tệp theo mẫu |
| `YT_CAIDAT` | YT CAD / Hệ thống | Cài đặt in PDF và nhận diện khung tên |
| `YT_ABOUT` | YT CAD / Hệ thống | Thông tin phiên bản và môi trường |
| `YT_RIBBON` | YT CAD / Hệ thống | Dựng lại các tab (khi bị mất sau khi đổi workspace) |
| `YT_DANHMUC` | YT CAD / Hệ thống | Xuất danh mục lệnh (kèm JSON schema đầu vào/đầu ra) ra `%LOCALAPPDATA%\YFaster\catalog.json` |

Panel không có lệnh được ẩn (không còn nút "Đang phát triển").

**Lớp dịch vụ headless cho AI agent.** Lệnh có nghiệp vụ được viết thành `CommandService<TIn,TOut>` (đầu vào/đầu ra là
DTO, tuần tự hóa JSON), chạy qua `ServiceRunner` (khóa document, transaction, `dryRun`, chỉ đọc thì không commit) và ghi
nhật ký vào `%LOCALAPPDATA%\YFaster\journal.log`. `YT_DANHMUC` xuất danh mục để sau này một cầu nối MCP gọi được lệnh
mà không cần giao diện.

## Build và cài đặt (Windows)

Yêu cầu: .NET SDK 10 (build được cả 3 target), PowerShell 7 hoặc Windows PowerShell 5.1.

```powershell
./build/build.ps1 -Install      # build, chạy test, đóng gói dist/YFaster.bundle và cài cho người dùng hiện tại
./build/build.ps1 -Uninstall    # gỡ
```

**Cài từ bản build CI (không cần build):** tab Actions → workflow `civil3d` → artifact `YFaster-civil3d`. Giải nén được thư mục
`YFaster.bundle\` cùng `install.cmd`, `kiem-tra.cmd`; đóng AutoCAD/Civil 3D rồi bấm đúp `install.cmd` (gỡ: `install.cmd -Uninstall`).
Không đổi tên thư mục `YFaster.bundle`: Autoloader chỉ nạp thư mục có đuôi `.bundle`.

`install.cmd` mặc định chép vào `%ProgramFiles%\Autodesk\ApplicationPlugins\YFaster.bundle` (mọi người dùng; tự hỏi quyền Admin).
AutoCAD/Civil 3D 2026 trở đi **không nạp** bundle trong `%ProgramData%\Autodesk\ApplicationPlugins` (Autodesk bỏ vị trí này vì lý do bảo mật),
còn `%APPDATA%\Autodesk\ApplicationPlugins` không được tin cậy sẵn (SECURELOAD): máy mới sẽ bỏ qua bundle ở đó mà không báo.
Script còn thêm thư mục bundle vào TRUSTEDPATHS, gỡ chặn file tải từ Internet, xóa bản cài cũ ở vị trí khác và in bảng kiểm tra
các bản AutoCAD/Civil 3D trên máy. Cài riêng cho người dùng hiện tại: `install.cmd -CurrentUser`.
Máy vẫn không nhận: bấm đúp `kiem-tra.cmd` và gửi file `%LOCALAPPDATA%\YFaster\install.log`.

Mở AutoCAD/Civil 3D, tab **YT CAD** (và **YT Civil 3D** trong Civil 3D) xuất hiện. Nếu không thấy, gõ `YT_RIBBON`. Gõ `APPAUTOLOADER` → `List`
để kiểm tra bundle đã được nhận.

Để có nhóm lệnh Civil 3D trong bundle, máy build phải có Civil 3D cùng dòng phiên bản, hoặc đặt biến môi trường
`YT_C3D_DIR_R24`/`R25`/`R26`, hoặc copy DLL vào `lib/Civil3D/` (xem README trong đó). `-RequireCivil3D R25` (tạm thời; thêm R24 khi máy build có Civil 3D 2024)
làm build báo lỗi nếu thiếu. CI có Civil 3D chạy trên máy Yan qua self-hosted runner: xem `docs/SELF_HOSTED_RUNNER.md`.

Ngưỡng tiêu chuẩn đọc từ `config/standards.vi.json` (được đóng vào `Contents/Resources/` của bundle). Mọi giá trị
hiện là `null` vì chưa đối chiếu toàn văn tiêu chuẩn; không tự điền số liệu.

**Debug nhanh không cần bundle:** build `YFaster.AutoCAD`, trong AutoCAD gõ `NETLOAD` và chọn
`src/YFaster.AutoCAD/bin/Debug/<target>/YFaster.AutoCAD.dll` đúng với phiên bản đang chạy.

## Thêm một lệnh mới

Viết 1 phương thức với 2 attribute, Ribbon tự cập nhật, không phải sửa code Ribbon:

```csharp
[assembly: CommandClass(typeof(MyCommands))]

public sealed class MyCommands
{
    [CommandMethod("YT_DEM_TB")]
    [RibbonCommand(Discipline.CapDien, "Đếm\nthiết bị", Glyph = "Đ", Order = 10,
        Description = "Đếm block thiết bị điện theo tên.")]
    public void DemThietBi() { /* ... */ }
}
```

- **Tên lệnh bắt đầu bằng `YT_`** để gõ được khi đang bật bộ gõ tiếng Việt. Với `YF`, Telex hiểu `F` là dấu huyền và đổi thành `Ỳ`. Tránh thêm các tổ hợp sau: `S F R X J` hoặc chữ số đứng sau nguyên âm trong cùng một đoạn, chữ `W`, và các cặp `AA EE OO DD`. `CommandNameRules` trong Core kiểm tra các quy tắc này. Khi thêm lệnh mới, thêm tên vào `CommandNameRulesTests` để CI chặn tên sai. Plugin cũng cảnh báo ở dòng lệnh khi nạp phải tên vi phạm.
- `Discipline` quyết định panel và tab (chuyên ngành hạ tầng → tab YT Civil 3D; Thống kê, In ấn, Bảng biểu, Hệ thống → tab YT CAD). `Large = false` cho nút nhỏ.
- Logic tính toán đặt trong `YFaster.Core` (không gọi API AutoCAD) và viết test kèm theo.
- Lệnh có nghiệp vụ: viết `CommandService<TIn,TOut>`, khai báo `Service = typeof(...)` trong `RibbonCommand`, gọi qua `ServiceRunner.Run`.
- Lệnh dùng API Civil 3D đặt trong `YFaster.Civil3D`.
- Form mới kế thừa `YTFormBase` (theme, DPI, Esc đóng), viết kiểu Designer (`X.cs` + `X.Designer.cs`). Hiển thị bằng `Application.ShowModalDialog(form)`.

## Giấy phép

MIT. Xem `LICENSE`.
