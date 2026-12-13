using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Civil3D.KhaoSat;
using YFaster.Core;
using YFaster.Core.SanNen;
using YFaster.Core.Services;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using CivilDb = Autodesk.Civil.DatabaseServices;

[assembly: CommandClass(typeof(YFaster.Civil3D.SanNen.SanNenCommands))]

namespace YFaster.Civil3D.SanNen
{
    /// <summary>Lệnh giao diện nhóm San nền.</summary>
    public sealed class SanNenCommands
    {
        private static readonly CultureInfo Cu = CultureInfo.CurrentCulture;

        [CommandMethod("YT_SN_KHOILUONG")]
        [RibbonCommand(Discipline.SanNen, "Khối lượng\nlưới ô vuông", Glyph = "▦", Order = 10,
            TooltipTitle = "Khối lượng san nền theo lưới ô vuông",
            Tooltip = "Chọn mặt tự nhiên, mặt thiết kế (hoặc mặt phẳng), ranh giới, cạnh ô. Tính đào/đắp từng ô, vẽ lưới và cao độ nút, xuất Excel.",
            Description = "Tính khối lượng đào đắp san nền theo lưới ô vuông trong ranh giới khép kín: cao độ tự nhiên lấy từ mặt "
                + "ExistingSurfaceName, cao độ thiết kế từ mặt DesignSurfaceName hoặc mặt phẳng (Z0 tại X0,Y0 và độ dốc %). "
                + "Method OVuong: công thức ô vuông (ô chuyển tiếp a²(Σh⁺)²/4Σ|h|), ô lẻ theo tỉ lệ diện tích; TamGiac: chia 2 tam giác, "
                + "tính chính xác cả ô lẻ. h = Z thiết kế − Z tự nhiên (dương = đắp). Vẽ lưới, cao độ nút, khối lượng ô (layer YT_SN_*) "
                + "nếu DrawGrid; ghi .xlsx nếu có ExcelPath. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(GridVolumeService))]
        public void KhoiLuong()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;

            var eg = Prompts.PickSurface(ed, "Chọn mặt tự nhiên: ");
            if (eg.IsNull) return;
            var input = new GridVolumeInput { ExistingSurfaceName = SurfaceName(doc!.Database, eg) };
            if (!AskDesign(ed, doc.Database, out var src, out var fgName, out var plane)) return;
            input.DesignSource = src;
            input.DesignSurfaceName = fgName;
            input.Plane = plane;

            var b = Prompts.PickBoundary(ed, "Chọn ranh giới san nền (polyline khép kín): ");
            if (b.IsNull) return;
            input.BoundaryHandle = b.Handle.ToString();

            double? cell = Prompts.Double(ed, "Cạnh ô lưới, m", 20, false, out bool cancel);
            if (cancel || !cell.HasValue) return;
            input.CellSize = cell.Value;

            string? m = Prompts.Keyword(ed, "Cách tính", "OVuong", ("OVuong", "Ô vuông"), ("TamGiac", "Tam giác"));
            if (m == null) return;
            input.Method = m == "TamGiac" ? GridVolumeMethod.TamGiac : GridVolumeMethod.OVuong;
            bool? draw = Prompts.YesNo(ed, "Vẽ lưới, cao độ nút và khối lượng lên bản vẽ?", true);
            if (draw == null) return;
            input.DrawGrid = draw.Value;

            var res = KhaoSatCommands.Run(ed, "YT_SN_KHOILUONG", () => ServiceRunner.Run(new GridVolumeService(), input));
            if (res == null) return;

            var headers = new[] { "Ô", "Trạng thái", "Diện tích (m²)", "h1", "h2", "h3", "h4", "h tb (m)", "Đào (m³)", "Đắp (m³)" };
            string H(double? v) => v.HasValue ? v.Value.ToString("0.00", Cu) : string.Empty;
            var rows = res.Cells.OrderBy(c => c.J).ThenBy(c => c.I).Select(c => (IReadOnlyList<string>)new[]
            {
                c.Name,
                c.Status == CellStatus.Day ? "Đầy" : c.Status == CellStatus.Le ? "Lẻ" : "Thiếu cao độ",
                c.Area.ToString("N2", Cu), H(c.CornerHeights[0]), H(c.CornerHeights[1]), H(c.CornerHeights[2]), H(c.CornerHeights[3]),
                H(c.MeanHeight), c.Cut.ToString("N2", Cu), c.Fill.ToString("N2", Cu),
            }).ToList();
            HostInfo.ApplyThemeToUi();
            using (var form = new TableResultForm("Khối lượng san nền",
                       res.Cells.Count + " ô, cạnh " + res.CellSize.ToString("0.##", Cu) + " m, " + (res.Method == GridVolumeMethod.OVuong ? "phương pháp ô vuông" : "chia tam giác")
                       + ". h = thiết kế − tự nhiên.",
                       headers, rows,
                       "Đào " + res.TotalCut.ToString("N2", Cu) + " m³ · Đắp " + res.TotalFill.ToString("N2", Cu) + " m³ · Đắp − đào " + res.Balance.ToString("N2", Cu) + " m³"))
            {
                form.ExcelWorkbookFactory = () => GridVolumeCalculator.ToWorkbook(res, "BẢNG TÍNH KHỐI LƯỢNG SAN NỀN");
                AcApp.ShowModalDialog(form);
            }
        }

        [CommandMethod("YT_SN_DOCDOC")]
        [RibbonCommand(Discipline.SanNen, "Kiểm tra\nđộ dốc", Glyph = "%", Order = 20,
            TooltipTitle = "Kiểm tra độ dốc san nền",
            Tooltip = "Tính độ dốc mặt thiết kế theo từng ô lưới, liệt kê ô dốc nhỏ hơn tối thiểu (đọng nước) hoặc lớn hơn tối đa.",
            Description = "Chia ranh giới thành lưới ô vuông (CellSize), tính độ dốc mặt thiết kế (mặt Civil 3D hoặc mặt phẳng) trong từng ô "
                + "theo 4 góc, so với MinSlopePercent/MaxSlopePercent. Bỏ trống MinSlopePercent thì lấy mục sn.doc_san_nen_toi_thieu trong "
                + "standards.vi.json (hiện chưa có giá trị đã đối chiếu → chỉ thống kê). Trả ô vi phạm, hướng dốc xuống. Chỉ đọc.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(SlopeCheckService))]
        public void DoDoc()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            if (!AskDesign(ed, doc!.Database, out var src, out var fgName, out var plane)) return;
            var b = Prompts.PickBoundary(ed, "Chọn ranh giới (polyline khép kín): ");
            if (b.IsNull) return;
            double? cell = Prompts.Double(ed, "Cạnh ô lưới, m", 10, false, out bool cancel);
            if (cancel || !cell.HasValue) return;
            double? min = Prompts.Double(ed, "Độ dốc nhỏ nhất, % (Enter = theo standards.vi.json)", null, true, out cancel);
            if (cancel) return;
            double? max = Prompts.Double(ed, "Độ dốc lớn nhất, % (Enter = không kiểm)", null, true, out cancel);
            if (cancel) return;

            var input = new SlopeCheckInput
            {
                DesignSource = src, DesignSurfaceName = fgName, Plane = plane, BoundaryHandle = b.Handle.ToString(),
                CellSize = cell.Value, MinSlopePercent = min, MaxSlopePercent = max,
            };
            var res = KhaoSatCommands.Run(ed, "YT_SN_DOCDOC", () => ServiceRunner.Run(new SlopeCheckService(), input));
            if (res == null) return;

            ed.WriteMessage("\n[YFaster] " + res.CellCount + " ô: độ dốc " + res.MinSlopeFound.ToString("0.00", Cu) + "% – "
                            + res.MaxSlopeFound.ToString("0.00", Cu) + "%, trung bình " + res.MeanSlope.ToString("0.00", Cu) + "%; "
                            + res.Issues.Count + " ô vi phạm.");
            foreach (var n in res.Notes) ed.WriteMessage("\n[YFaster] " + n);
            if (res.Issues.Count == 0) return;

            var headers = new[] { "Ô", "Độ dốc (%)", "Ngưỡng (%)", "Vi phạm", "Hướng dốc xuống (°)", "x tâm", "y tâm" };
            var rows = res.Issues.Select(i => (IReadOnlyList<string>)new[]
            {
                i.CellName, i.SlopePercent.ToString("0.00", Cu), i.Limit.ToString("0.00", Cu),
                i.Kind == SlopeIssueKind.NhoHonToiThieu ? "Nhỏ hơn tối thiểu" : "Lớn hơn tối đa",
                i.DownhillAzimuth.ToString("0", Cu), i.CenterX.ToString("0.00", Cu), i.CenterY.ToString("0.00", Cu),
            }).ToList();
            HostInfo.ApplyThemeToUi();
            using (var form = new TableResultForm("Kiểm tra độ dốc san nền", res.Issues.Count + " ô vi phạm / " + res.CellCount + " ô",
                                                  headers, rows, string.Join(" ", res.Notes)))
            {
                AcApp.ShowModalDialog(form);
            }
        }

        /// <summary>Hỏi nguồn thiết kế: chọn mặt, hoặc mặt phẳng (điểm gốc, Z0, độ dốc theo x, y).</summary>
        private static bool AskDesign(Editor ed, Database db, out DesignSource src, out string? surfaceName, out DesignPlane? plane)
        {
            src = DesignSource.MatThietKe; surfaceName = null; plane = null;
            string? k = Prompts.Keyword(ed, "Cao độ thiết kế lấy từ", "MatThietKe", ("MatThietKe", "Mặt thiết kế"), ("MatPhang", "Mặt phẳng"));
            if (k == null) return false;
            if (k == "MatThietKe")
            {
                var id = Prompts.PickSurface(ed, "Chọn mặt thiết kế: ");
                if (id.IsNull) return false;
                surfaceName = SurfaceName(db, id);
                return true;
            }
            src = DesignSource.MatPhang;
            var pr = ed.GetPoint("\nĐiểm gốc mặt phẳng: ");
            if (pr.Status != PromptStatus.OK) return false;
            var origin = pr.Value.TransformBy(ed.CurrentUserCoordinateSystem); // UCS → WCS
            double? z0 = Prompts.Double(ed, "Cao độ thiết kế tại điểm gốc, m", null, false, out bool c1);
            if (c1 || !z0.HasValue) return false;
            double? ix = Prompts.Double(ed, "Độ dốc theo trục X bản vẽ (Đông), % (dương = lên về phía Đông)", 0, false, out bool c2);
            if (c2) return false;
            double? iy = Prompts.Double(ed, "Độ dốc theo trục Y bản vẽ (Bắc), % (dương = lên về phía Bắc)", 0, false, out bool c3);
            if (c3) return false;
            plane = new DesignPlane { X0 = origin.X, Y0 = origin.Y, Z0 = z0.Value, SlopeXPercent = ix ?? 0, SlopeYPercent = iy ?? 0 };
            return true;
        }

        private static string SurfaceName(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                return ((CivilDb.Surface)tr.GetObject(id, OpenMode.ForRead)).Name;
        }
    }
}
