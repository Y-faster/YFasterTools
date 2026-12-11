# Đặc tả GĐ0 — Nền tảng YFaster Tools

Phạm vi theo kế hoạch Yan đã duyệt ngày 11/12/2026. GĐ0 không có tính toán kỹ thuật chuyên ngành, nên đặc tả này
do điều phối viết cùng các file hợp đồng trong `YFaster.Core` (các file có chữ "HỢP ĐỒNG" trong chú thích).
Không đổi chữ ký public của file hợp đồng; cần đổi thì báo điều phối.

## Quy tắc chung cho mọi agent

- C#, `LangVersion latest`, `Nullable enable`, `ImplicitUsings disable` (xem `Directory.Build.props`).
- `YFaster.Core` là `netstandard2.0`, **không** thêm PackageReference nào (tránh xung đột DLL trong tiến trình AutoCAD 2024 .NET Framework 4.8).
- Plugin build 3 target: `net48` (AutoCAD 2024), `net8.0-windows` (2025, 2026), `net10.0-windows` (2027). Code phải biên dịch ở cả 3; không dùng API chỉ có trên .NET 5+ trong code chung với net48 (ví dụ `string.Contains(string, StringComparison)`, `Dictionary.GetValueOrDefault`, ranges `^1`).
- Tên lệnh: tiền tố `YT_`, qua `CommandNameRules`. Lệnh mới phải được thêm vào `CommandNameRulesTests`.
- Chuỗi hiển thị tiếng Việt có dấu. Chú thích code tiếng Việt.
- Không commit DLL của Autodesk, bản vẽ hay số liệu dự án.
- Chỉ sửa file trong phạm vi gói việc của mình. File dùng chung (hợp đồng Core, `Directory.Build.props`, test tên lệnh) do điều phối sửa.
- Lệnh build/test trên Linux: `dotnet build YFaster.sln -c Release` và `dotnet test tests/YFaster.Core.Tests -c Release`.
  `YFaster.Civil3D` được build rỗng trên máy không có Civil 3D (cảnh báo là bình thường).

## Hạng mục và tiêu chí nghiệm thu

### H1. Build Civil 3D bằng GitHub Actions self-hosted runner trên máy Yan

- Workflow mới `.github/workflows/civil3d.yml`:
  - `on: push` (mọi nhánh) và `workflow_dispatch`. **Không** có `pull_request`/`pull_request_target` (repo public: PR từ fork không bao giờ chạy trên máy Yan; fork cũng không push được vào repo).
  - Job có `if: github.event.repository.fork == false && github.repository_owner == 'Y-faster'` (chặn khi repo bị fork kèm workflow).
  - `runs-on: [self-hosted, windows, x64, civil3d]`.
  - `permissions: contents: read`; `actions/checkout` với `persist-credentials: false`, `clean: true`.
  - `concurrency` theo nhánh, `cancel-in-progress: true`.
  - Chạy `./build/build.ps1 -Configuration Release -RequireCivil3D R24,R25` và upload `dist/YFaster.bundle` (artifact `YFaster.bundle-civil3d`, giữ 14 ngày).
- `build/build.ps1` thêm tham số `-RequireCivil3D <string[]>` (ví dụ `R24,R25`): nếu series trong danh sách mà không có `YFaster.Civil3D.dll` thì ném lỗi (job đỏ). Thêm bước copy `config/standards.vi.json` vào `Contents/Resources/` của bundle.
- `YFaster.Civil3D.csproj`: target `net8.0-windows` (R25) dò DLL Civil 3D theo thứ tự `lib/Civil3D/R25` → `AutoCAD 2025` → `AutoCAD 2026`; cho phép ghi đè thư mục bằng biến môi trường `YT_C3D_DIR_R24`, `YT_C3D_DIR_R25`, `YT_C3D_DIR_R26` (thư mục chứa `AeccDbMgd.dll`; `AecBaseMgd.dll` tìm ở cùng thư mục hoặc `..\ACA\`). In thông điệp (Message importance high) cho biết đã dùng DLL nào.
- Workflow `build.yml` (GitHub-hosted) giữ nguyên chạy cho `pull_request`, an toàn với fork.
- Tài liệu `docs/SELF_HOSTED_RUNNER.md` (tiếng Việt, từng bước làm được ngay): yêu cầu máy (Windows x64, Civil 3D 2024 + 2025 hoặc 2026, .NET SDK 8 và 10, Git, PowerShell 7), tạo runner trong Settings → Actions → Runners với nhãn `civil3d`, chạy runner như Windows service dưới tài khoản cục bộ ít quyền (không phải Admin), thiết lập repo "Require approval for all outside collaborators" cho fork PR, không dùng `pull_request_target`, cách tắt/bật runner, cách kiểm tra job, xử lý lỗi thường gặp, rủi ro còn lại.

### H2. Chuyển YFaster.UI từ WPF sang WinForms (6 bước trong kế hoạch)

- `YFaster.UI.csproj`: `UseWindowsForms` thay `UseWPF`; xóa `Themes/*.xaml`, `Windows/*.xaml(.cs)`, `ThemeManager.cs`, `YFWindowBase.cs`.
- API public mới (namespace `YFaster.UI`, `YFaster.UI.Forms`, `YFaster.UI.Controls`, `YFaster.UI.Icons`):
  - `YFaster.UI.ThemeHelper`: `static bool IsDark { get; set; }` (mặc định true), `static void Apply(Control root)` tô màu đệ quy (Form, Panel, Label, Button, TextBox, DataGridView, StatusStrip/ToolStrip...), `static Color Accent`.
  - `YFaster.UI.Forms.YTFormBase : Form`: font Segoe UI 9pt, `AutoScaleMode.Dpi`, `StartPosition.CenterParent`, `KeyPreview` + Esc đóng form, `ShowInTaskbar = false`, áp theme khi `OnLoad`, nhớ vị trí/kích thước form theo tên lớp trong phiên (static dictionary).
  - `YFaster.UI.Controls.ResultGrid : UserControl` (hoặc DataGridView kế thừa): chỉ đọc, `SetData(IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows)`, `CopyToClipboard()` (TSV qua `TabularText.ToTsv`), `ExportCsv(string path)` (UTF-8 có BOM qua `TabularText.ToCsv`), sự kiện `RowActivated(int rowIndex)` (double-click/Enter — để sau này zoom tới đối tượng).
  - `YFaster.UI.Forms.TableResultForm(string title, string subtitle, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows, string footer)`: tiêu đề, phụ đề, ResultGrid, chân trang, nút "Sao chép (Excel)", "Xuất CSV...", "Đóng". Thuộc tính `ResultGrid Grid { get; }`.
  - `YFaster.UI.Forms.AboutForm(string version, string hostInfo)`: tên sản phẩm, phiên bản, môi trường, giấy phép MIT, link GitHub `https://github.com/Y-faster/YFasterTools` (LinkLabel), nút Đóng.
  - `YFaster.UI.Icons.IconFactory.Create(string glyph, string colorHex, int size) : System.Drawing.Bitmap` (ô bo góc màu chuyên ngành + ký tự trắng, anti-alias).
- Form viết theo kiểu Designer (`X.cs` + `X.Designer.cs` với `InitializeComponent`) để Yan mở được bằng Visual Studio Designer. Bố cục bằng `TableLayoutPanel`/`Dock`, không tọa độ tuyệt đối cho phần co giãn.
- Không tham chiếu AutoCAD trong YFaster.UI.

### H3. Lớp dịch vụ headless + danh mục lệnh (phương án C về MCP)

- Hợp đồng Core đã có: `Services/CommandService.cs`, `Services/ServiceContext.cs`, `Services/CommandAccess.cs`, `RibbonCommandAttribute` (Description, Access, Service), `Json/*`, `Catalog/CatalogExporter.cs`.
- Core (agent Lập trình Core): hiện thực `JsonValue`, `JsonDto`, `JsonSchemaGenerator`, `CatalogExporter` đúng chú thích hợp đồng.
- AutoCAD (agent Lập trình AutoCAD/Civil 3D):
  - `YFaster.AutoCAD.Services.AcadServiceContext : ServiceContext` có `Document`, `Database`, `Transaction`, `Editor?`.
  - `YFaster.AutoCAD.Services.ServiceRunner.Run<TIn,TOut>(CommandService<TIn,TOut> service, TIn input, bool dryRun = false)`: lấy document đang mở (không có → `ServiceException`), `LockDocument`, `StartTransaction`, gọi dịch vụ; `Access == ReadOnly` hoặc `dryRun` → `Abort`, ngược lại `Commit`; lỗi → `Abort` rồi ném lại. Ghi nhật ký qua `OperationJournal` (thời điểm, lệnh, dryRun, thành công/lỗi, số thông điệp; đầu vào dạng JSON qua `JsonDto.Serialize(input, false)`), giữ tối đa 200 mục trong bộ nhớ và ghi nối vào `%LOCALAPPDATA%\YFaster\journal.log` (lỗi ghi file bị nuốt).
  - Undo: lệnh gọi từ dòng lệnh/Ribbon đã là một nhóm Undo của AutoCAD. Ghi chú trong code: MCP bridge sau này phải gọi qua `DocumentCollection.ExecuteInCommandContextAsync` để giữ nguyên tắc "mỗi lần gọi là một nhóm Undo".
  - `CommandCatalog.Discover()` giữ nguyên cơ chế; thêm `CommandCatalog.ExportJson()` dùng `CatalogExporter`.
  - Lệnh mới `YT_DANHMUC` (panel HeThong, nút nhỏ, ReadOnly): xuất danh mục lệnh ra `%LOCALAPPDATA%\YFaster\catalog.json`, in đường dẫn và số lệnh ra dòng lệnh.
  - Ribbon: `RibbonBuilder` dựng 2 tab theo `RibbonLayout.Build` (tab Civil 3D chỉ khi Civil 3D đã nạp; panel rỗng ẩn). Ảnh nút: chuyển `System.Drawing.Bitmap` từ `IconFactory` sang `ImageSource` WPF (YFaster.AutoCAD giữ `UseWPF` chỉ cho Ribbon, thêm `UseWindowsForms`). Không còn nút "Đang phát triển".
  - Lệnh dùng `Application.ShowModalDialog(form)` thay `ShowModalWindow`; theme: `ThemeHelper.IsDark` theo `COLORTHEME` (0 = tối).
  - Infrastructure (`Log`, `HostInfo`, `Civil3DLoader`, `ServiceRunner`, `AcadServiceContext`) chuyển sang `public` để YFaster.Civil3D dùng lại.
- Civil 3D: `YFaster.Civil3D` tham chiếu `YFaster.AutoCAD` (`Private=false`).

### H4. Ribbon 2 tab, tách Discipline — đã có trong hợp đồng Core (`Discipline`, `DisciplineInfo`, `RibbonLayout.Build`)

Gán lệnh hiện có: `YT_TONGDAI` → ThongKe (nút lớn), `YT_ABOUT`, `YT_RIBBON`, `YT_DANHMUC` → HeThong (nút nhỏ), `YT_C3D_TUYEN` → GiaoThong.

### H5. File cấu hình ngưỡng tiêu chuẩn

- Hợp đồng: `Standards/StandardsConfig.cs`. Agent Lập trình Core hiện thực.
- File `config/standards.vi.json` (ở gốc repo): khung các ngưỡng GĐ1–GĐ3 sẽ cần, **`value: null` và `status: "ChuaDoiChieu"` cho mọi mục**, vì chưa đối chiếu toàn văn tiêu chuẩn (quy tắc: không tự suy đoán số liệu). Mỗi mục có `standard` và `clause` ở mức đã biết (clause có thể là "cần tra"). Ít nhất các mục: độ dốc tối thiểu cống thoát nước theo đường kính, độ sâu chôn cống tối thiểu (dưới đường xe chạy / vỉa hè), khoảng cách giếng thăm tối đa theo đường kính, vận tốc tối thiểu/tối đa trong cống, độ sâu chôn ống cấp nước tối thiểu, áp lực tự do tối thiểu mạng cấp nước, bán kính phục vụ trụ cứu hỏa, bán kính đường cong nằm tối thiểu theo tốc độ thiết kế, độ dốc dọc tối đa theo tốc độ thiết kế, độ dốc san nền tối thiểu.
- Căn cứ: TCVN 7957:2023 (thoát nước), TCVN 13606:2023 (cấp nước), TCVN 13592:2022 (đường đô thị), QCVN 07:2023/BXD và sửa đổi 1:2025.

### H6. Cổng 0: YT_C3D_TUYEN

- Core: `GiaoThong/AlignmentList.cs` (hợp đồng) — agent Core hiện thực `AlignmentListBuilder.Build`.
- Civil 3D: `AlignmentListService : CommandService<AlignmentListInput, AlignmentListResult>` (ReadOnly, `CommandName = "YT_C3D_TUYEN"`): đọc `CivilApplication.ActiveDocument.GetAlignmentIds()` qua `AcadServiceContext.Transaction`, tạo `AlignmentInfo` (Name, StartingStation, EndingStation, Length, AlignmentType.ToString()), gọi `AlignmentListBuilder.Build`. Lệnh `YT_C3D_TUYEN` gọi `ServiceRunner.Run`, in tổng ra dòng lệnh, mở `TableResultForm` (cột: Tên tuyến, Lý trình đầu, Lý trình cuối, Chiều dài (m), Loại). Attribute khai báo `Service = typeof(AlignmentListService)` và `Description`.
- Chỉ dùng API Civil 3D tồn tại ở cả 2024 và 2025/2026.
- Nghiệm thu thật: Yan chạy checklist `docs/CHECKLIST_GD0.md` trên Civil 3D 2024 và 2025/2026.

## Kiểm thử (agent Kiểm thử, viết từ đặc tả, song song với Lập trình)

Unit test xUnit trong `tests/YFaster.Core.Tests` cho: `RibbonLayout.Build`, `DisciplineInfo`, `RibbonCommandAttribute.RequiresCivil3D`/`EffectiveDescription`,
`CommandService.TryGetIoTypes`, `JsonValue` (parse/xuất, lỗi cú pháp, Unicode tiếng Việt, escape), `JsonDto` (vòng đi-về, enum, null, list, nested, camelCase),
`JsonSchemaGenerator`, `CatalogExporter`, `StandardsConfig` (Parse, Merge, GetValue khi null/thiếu/chưa đối chiếu, Validate), `AlignmentListBuilder`,
tên lệnh mới `YT_DANHMUC`, và kiểm tra file `config/standards.vi.json` thật trong repo parse được và `Validate()` rỗng.
