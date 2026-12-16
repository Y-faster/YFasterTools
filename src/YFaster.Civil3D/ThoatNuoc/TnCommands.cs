using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core;
using YFaster.Core.Json;
using YFaster.Core.Services;
using YFaster.Core.Standards;
using YFaster.Core.ThoatNuoc;
using YFaster.UI.Forms;
using YFaster.UI.Forms.ThoatNuoc;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.Civil3D.ThoatNuoc.TnCommands))]

namespace YFaster.Civil3D.ThoatNuoc
{
    /// <summary>Lệnh giao diện nhóm Thoát nước: form WinForms thu tham số, gọi dịch vụ headless, hiện bảng kết quả.</summary>
    public sealed class TnCommands
    {
        private static readonly CultureInfo Cu = CultureInfo.CurrentCulture;

        // Tham số lần chạy trước trong phiên (giữ lựa chọn khi mở lại form)
        private static PipeCheckInput? _lastCheck;
        private static PipeScheduleInput? _lastSchedule;
        private static StructureNumberingInput? _lastNumbering;

        [CommandMethod("YT_TN_QAQC")]
        [RibbonCommand(Discipline.ThoatNuoc, "Soát\nmạng cống", Glyph = "✓", Order = 10,
            TooltipTitle = "Soát mạng cống thoát nước (QA/QC)",
            Tooltip = "Kiểm tra độ dốc tối thiểu theo D, dốc ngược, độ sâu chôn, khoảng cách giếng, nối cống tại giếng theo ngưỡng TCVN 7957 trong tệp cấu hình.",
            Description = "Soát Pipe Network Civil 3D: độ dốc tối thiểu theo đường kính (tn.doc_toi_thieu_d<mm>), dốc ngược/dốc bằng theo chiều chảy, "
                + "độ sâu chôn tới đỉnh ngoài ống (tn.do_sau_chon_duoi_duong / _via_he, hoặc MinCoverOverride) với cao độ đất lấy trên mặt "
                + "GroundSurfaceName hoặc cao độ nắp giếng, khoảng cách giếng tối đa (tn.kc_gieng_tham_toi_da_d<mm>), nối cống tại giếng "
                + "(đáy cống ra cao hơn cống vào, đáy giếng cao hơn đáy cống, cống ra nhỏ hơn, đáy cống nhỏ thấp hơn cống lớn, tùy chọn nối đỉnh). "
                + "Ngưỡng chưa nhập thì bỏ qua bước đó và ghi chú. Trả danh sách lỗi/cảnh báo kèm tọa độ. Chỉ đọc.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(PipeCheckService))]
        public void SoatMangCong()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            if (!Lists(ed, out var nets, out var surfs, out _, out _)) return;

            PipeCheckInput input;
            HostInfo.ApplyThemeToUi();
            using (var form = new TnCheckForm(nets, surfs, TnThresholds.Describe(TnStandards.Load()), _lastCheck))
            {
                form.OpenThresholdFileRequested += () => TnStandards.OpenOverrideFile(ed);
                if (AcApp.ShowModalDialog(form) != System.Windows.Forms.DialogResult.OK) return;
                input = form.Input;
            }
            _lastCheck = input;

            var res = RunSafe(ed, "YT_TN_QAQC", () => ServiceRunner.Run(new PipeCheckService(), input));
            if (res == null) return;
            foreach (var n in res.Notes) ed.WriteMessage("\n[YFaster] " + n);

            var headers = new[] { "Mức", "Loại", "Đối tượng", "Tên", "Giá trị", "Ngưỡng", "Đơn vị", "Nội dung", "Mạng", "X", "Y" };
            var rows = res.Issues.Select(i => (IReadOnlyList<string>)new[]
            {
                i.Severity == TnSeverity.Loi ? "Lỗi" : "Cảnh báo",
                PipeNetworkChecker.KindText(i.Kind),
                i.ObjectKind,
                i.Name,
                i.Value.HasValue ? i.Value.Value.ToString("0.###", Cu) : string.Empty,
                i.Limit.HasValue ? i.Limit.Value.ToString("0.###", Cu) : string.Empty,
                i.Unit,
                i.Message,
                i.Network,
                i.X.ToString("0.000", Cu),
                i.Y.ToString("0.000", Cu),
            }).ToList();
            string footer = res.ErrorCount + " lỗi, " + res.WarningCount + " cảnh báo."
                            + (res.Notes.Count > 0 ? " Ghi chú: " + string.Join(" ", res.Notes) : string.Empty);
            using (var form = new TableResultForm("Soát mạng cống thoát nước",
                       res.PipeCount + " cống, " + res.StructureCount + " giếng, " + res.NetworkCount + " mạng. Nhấp đúp một dòng để phóng tới đối tượng.",
                       headers, rows, footer))
            {
                form.Grid.RowActivated += r => { if (r >= 0 && r < res.Issues.Count) ZoomTo(ed, res.Issues[r].X, res.Issues[r].Y); };
                AcApp.ShowModalDialog(form);
            }
        }

        [CommandMethod("YT_TN_THONGKE")]
        [RibbonCommand(Discipline.ThoatNuoc, "Thống kê\ncống, giếng", Glyph = "Σ", Order = 20,
            TooltipTitle = "Thống kê cống, giếng và khối lượng hào",
            Tooltip = "Bảng cống (D, vật liệu, chiều dài, độ dốc, độ sâu), bảng giếng, tổng hợp theo cỡ và khối lượng đào/đệm/đắp hào. Xuất Excel 3 sheet.",
            Description = "Đọc Pipe Network (NetworkNames, rỗng = mọi mạng): mỗi cống tên, giếng đầu/cuối theo chiều chảy, cỡ (PartSizeName), vật liệu, D, "
                + "chiều dài bằng, độ dốc ‰, cao độ đáy, cao độ đất (mặt GroundSurfaceName lấy mẫu SampleStep m, hoặc cao độ nắp giếng), độ sâu đào; "
                + "mỗi giếng tọa độ, cao độ nắp/đáy, chiều sâu; tổng hợp chiều dài theo cỡ + vật liệu, số giếng theo loại. Khối lượng hào ước tính "
                + "theo Trench (mở rộng mỗi bên, đệm, hệ số mái). Ghi .xlsx (CONG, GIENG, TONG HOP) nếu có ExcelPath. Chỉ đọc bản vẽ.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(PipeScheduleService))]
        public void ThongKe()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            if (!Lists(ed, out var nets, out var surfs, out _, out _)) return;

            PipeScheduleInput input;
            HostInfo.ApplyThemeToUi();
            using (var form = new TnScheduleForm(nets, surfs, _lastSchedule))
            {
                if (AcApp.ShowModalDialog(form) != System.Windows.Forms.DialogResult.OK) return;
                input = form.Input;
            }
            _lastSchedule = input;

            var res = RunSafe(ed, "YT_TN_THONGKE", () => ServiceRunner.Run(new PipeScheduleService(), input));
            if (res == null) return;
            foreach (var n in res.Notes) ed.WriteMessage("\n[YFaster] " + n);

            bool tr = res.Trench.Compute;
            string N(double? v, string f = "N2") => v.HasValue ? v.Value.ToString(f, Cu) : string.Empty;
            var headers = new List<string> { "Mạng", "Tên cống", "Từ giếng", "Đến giếng", "Cỡ", "Vật liệu", "D (mm)", "L (m)", "i (‰)", "Đáy đầu", "Đáy cuối", "Đất đầu", "Đất cuối", "Sâu đầu", "Sâu cuối" };
            if (tr) headers.AddRange(new[] { "B hào (m)", "V đào (m³)", "V đệm (m³)", "V ống (m³)", "V đắp trả (m³)" });
            var rows = res.Pipes.Select(p =>
            {
                var r = new List<string>
                {
                    p.Network, p.Name, p.From, p.To, p.SizeName, p.Material, p.DiameterMm.ToString(Cu), N(p.Length), N(p.SlopePermille),
                    N(p.InvertUp, "0.000"), N(p.InvertDown, "0.000"), N(p.GroundUp, "0.000"), N(p.GroundDown, "0.000"), N(p.DepthUp), N(p.DepthDown),
                };
                if (tr) r.AddRange(new[] { N(p.TrenchWidth), N(p.CutVolume), N(p.BeddingVolume), N(p.PipeVolume), N(p.BackfillVolume) });
                return (IReadOnlyList<string>)r;
            }).ToList();
            var sum = string.Join("; ", res.PipeSummary.Select(s => (s.SizeName.Length > 0 ? s.SizeName : "D" + s.DiameterMm) + " " + N(s.Length) + " m"));
            string footer = "Tổng " + N(res.TotalLength) + " m (" + sum + ") · " + res.Structures.Count + " giếng"
                            + (tr ? " · Đào " + N(res.TotalCut) + " m³, đệm " + N(res.TotalBedding) + " m³, đắp trả " + N(res.TotalBackfill) + " m³" : string.Empty);
            using (var form = new TableResultForm("Thống kê cống thoát nước",
                       res.Pipes.Count + " cống, " + res.Structures.Count + " giếng. \"Xuất Excel...\" ghi 3 sheet CONG, GIENG, TONG HOP. Nhấp đúp để phóng tới cống.",
                       headers, rows, footer))
            {
                form.ExcelWorkbookFactory = () => PipeSchedule.ToWorkbook(res);
                form.Grid.RowActivated += r =>
                {
                    if (r < 0 || r >= res.Pipes.Count) return;
                    var s = res.Structures.FirstOrDefault(x => x.Network == res.Pipes[r].Network && x.Name == res.Pipes[r].From);
                    if (s != null) ZoomTo(ed, s.X, s.Y);
                };
                AcApp.ShowModalDialog(form);
            }
        }

        [CommandMethod("YT_TN_GIENG")]
        [RibbonCommand(Discipline.ThoatNuoc, "Đánh số\ngiếng", Glyph = "#", Order = 30,
            TooltipTitle = "Đánh số giếng, hố ga hàng loạt",
            Tooltip = "Đánh số lại giếng trong một mạng theo lý trình tuyến hoặc theo dòng chảy; tùy chọn đổi tên cống theo giếng. Có xem trước.",
            Description = "Đổi tên giếng (Structure) của mạng NetworkName theo thứ tự: TheoTuyen = lý trình chiếu lên Alignment AlignmentName "
                + "(lọc MaxOffset); TheoDongChay = đi xuôi dòng từ StartStructureName tới cửa xả. Tên = Prefix + số (Digits chữ số, StartNumber, Step) + Suffix; "
                + "bỏ qua Null Structure nếu SkipNullStructures. RenamePipes: cống nối hai giếng được đánh số đặt tên theo PipeTemplate ({tu}, {den}). "
                + "Trùng tên với đối tượng khác → lỗi, không đổi gì. DryRun = chỉ trả danh sách tên cũ → mới. Ghi vào bản vẽ (Ctrl+Z hoàn tác).",
            Access = CommandAccess.Write,
            Service = typeof(StructureNumberingService))]
        public void DanhSoGieng()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            if (!Lists(ed, out var nets, out _, out var aligns, out var structs)) return;

            StructureNumberingInput input;
            HostInfo.ApplyThemeToUi();
            Func<StructureNumberingInput, StructureNumberingResult> preview = i =>
            {
                try
                {
                    return ServiceRunner.RunDetailed(new StructureNumberingService(), i, dryRun: true).Result;
                }
                catch (ServiceException ex)
                {
                    throw new InvalidOperationException(ex.Message, ex);
                }
            };
            using (var form = new TnNumberingForm(nets, aligns,
                       n => structs.TryGetValue(n, out var l) ? (IReadOnlyList<string>)l : new string[0], preview, _lastNumbering))
            {
                if (AcApp.ShowModalDialog(form) != System.Windows.Forms.DialogResult.OK) return;
                input = form.Input;
            }
            _lastNumbering = input;

            var res = RunSafe(ed, "YT_TN_GIENG", () => ServiceRunner.Run(new StructureNumberingService(), input));
            if (res == null) return;
            ed.Regen();
        }

        // ---------- dùng chung ----------

        private static T? RunSafe<T>(Editor ed, string command, Func<T> run) where T : class
        {
            try
            {
                return run();
            }
            catch (ServiceException ex)
            {
                ed.WriteMessage("\n[YFaster] " + ex.Message);
            }
            catch (System.Exception ex)
            {
                Log.Error(command + " thất bại", ex);
                ed.WriteMessage("\n[YFaster] " + command + " lỗi: " + ex.Message);
            }
            return null;
        }

        /// <summary>Đọc danh sách mạng, mặt, tuyến, giếng theo mạng (chỉ đọc). Không có mạng nào → báo và trả false.</summary>
        private static bool Lists(Editor ed, out List<string> networks, out List<string> surfaces, out List<string> alignments,
                                  out Dictionary<string, List<string>> structures)
        {
            networks = new List<string>();
            surfaces = new List<string>();
            alignments = new List<string>();
            structures = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            try
            {
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var ctx = new AcadServiceContext(doc, tr, true);
                    networks = TnReader.NetworkNames(ctx);
                    surfaces = CivilHelpers.SurfaceNames(ctx).OrderBy(n => n, NaturalComparer.Instance).ToList();
                    alignments = TnReader.AlignmentNames(ctx);
                    if (networks.Count > 0)
                    {
                        var snap = TnReader.Read(ctx, null, null, 0);
                        foreach (var g in snap.Structures.GroupBy(s => s.Network, StringComparer.OrdinalIgnoreCase))
                            structures[g.Key] = g.Select(s => s.Name).OrderBy(n => n, NaturalComparer.Instance).ToList();
                    }
                    tr.Abort();
                }
            }
            catch (ServiceException ex)
            {
                ed.WriteMessage("\n[YFaster] " + ex.Message);
                return false;
            }
            if (networks.Count == 0)
            {
                ed.WriteMessage("\n[YFaster] Bản vẽ chưa có mạng cống (Pipe Network) nào.");
                return false;
            }
            return true;
        }

        /// <summary>Phóng màn hình tới điểm (x, y) WCS, khung cao <paramref name="size"/> m.</summary>
        internal static void ZoomTo(Editor ed, double x, double y, double size = 30)
        {
            try
            {
                using (var view = ed.GetCurrentView())
                {
                    var wcsToDcs = (Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target)
                                    * Matrix3d.Displacement(view.Target - Point3d.Origin)
                                    * Matrix3d.PlaneToWorld(view.ViewDirection)).Inverse();
                    var c = new Point3d(x, y, 0).TransformBy(wcsToDcs);
                    double ratio = view.Width / Math.Max(view.Height, 1e-9);
                    view.CenterPoint = new Point2d(c.X, c.Y);
                    view.Height = size;
                    view.Width = size * ratio;
                    ed.SetCurrentView(view);
                }
            }
            catch (System.Exception ex)
            {
                Log.Error("Phóng tới đối tượng thất bại", ex);
            }
        }
    }

    /// <summary>
    /// Ngưỡng Thoát nước: đọc MỚI mỗi lần chạy (để sửa tệp ghi đè xong chạy lại là có hiệu lực, không cần khởi động lại),
    /// cùng đường dẫn với StandardsProvider: Contents/Resources/standards.vi.json + %LOCALAPPDATA%\YFaster\standards.override.json.
    /// </summary>
    internal static class TnStandards
    {
        public static string DefaultPath
        {
            get
            {
                string dir = Path.GetDirectoryName(typeof(StandardsProvider).Assembly.Location) ?? string.Empty;
                return Path.GetFullPath(Path.Combine(dir, "..", "..", "Resources", "standards.vi.json"));
            }
        }

        public static StandardsConfig? Load()
        {
            try
            {
                return File.Exists(DefaultPath) ? StandardsConfig.LoadFiles(DefaultPath, StandardsProvider.OverridePath) : null;
            }
            catch (System.Exception ex)
            {
                Log.Error("Không đọc được ngưỡng tiêu chuẩn", ex);
                return null;
            }
        }

        /// <summary>Mở tệp ghi đè; chưa có thì tạo từ các mục tn.* của tệp mặc định (giá trị giữ nguyên, thường là null).</summary>
        public static void OpenOverrideFile(Editor ed)
        {
            try
            {
                string path = StandardsProvider.OverridePath;
                if (!File.Exists(path))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    var file = new StandardsFile();
                    var def = File.Exists(DefaultPath) ? StandardsConfig.LoadFiles(DefaultPath, null) : null;
                    if (def != null) file.Items.AddRange(def.Items.Where(i => i.Id.StartsWith("tn.", StringComparison.OrdinalIgnoreCase)));
                    File.WriteAllText(path, JsonDto.Serialize(file), new UTF8Encoding(false));
                    ed.WriteMessage("\n[YFaster] Đã tạo tệp ghi đè ngưỡng: " + path);
                }
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("\n[YFaster] Không mở được tệp ngưỡng: " + ex.Message);
            }
        }
    }
}
