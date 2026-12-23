using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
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
using CivilDb = Autodesk.Civil.DatabaseServices;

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

        // Hộp thoại KHÔNG modal (quy tắc chung: chuyển qua lại được với bản vẽ). Mỗi lệnh một hộp thoại; gọi lại lệnh = đưa hộp thoại lên trước.
        private static System.Windows.Forms.Form? _checkForm, _scheduleForm, _numberingForm;
        private static System.Windows.Forms.Form? _checkResult, _scheduleResult;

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
            if (Reuse(_checkForm, doc!)) return;
            if (!Lists(ed, out var nets, out var surfs, out _, out _)) return;

            HostInfo.ApplyThemeToUi();
            var form = new TnCheckForm(nets, surfs, TnThresholds.Describe(TnStandards.Load()), TnStandards.WithSavedJoins(_lastCheck));
            var host = new TnHost(doc!, form);
            form.OpenThresholdFileRequested += () => TnStandards.OpenOverrideFile(ed);
            form.RunRequested += input =>
            {
                if (!host.EnsureActive()) { form.SetStatus("Chuyển về bản vẽ " + host.Name + " rồi bấm lại."); return; }
                _lastCheck = input;
                TnStandards.SaveJoins(input.JoinMethods);
                var res = RunSafe(ed, "YT_TN_QAQC", () => ServiceRunner.Run(new PipeCheckService(), input));
                if (res == null) { form.SetStatus("Không chạy được, xem thông báo trên dòng lệnh."); return; }
                foreach (var n in res.Notes) ed.WriteMessage("\n[YFaster] " + n);
                ShowCheckResult(host, res);
                form.SetStatus(res.ErrorCount + " lỗi, " + res.WarningCount + " cảnh báo. Sửa mạng trên bản vẽ rồi bấm Kiểm tra lại.");
            };
            Track(ref _checkForm, form);
        }

        private static void ShowCheckResult(TnHost host, PipeCheckResult res)
        {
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
            var form = new TableResultForm("Soát mạng cống thoát nước",
                res.PipeCount + " cống, " + res.StructureCount + " giếng, " + res.NetworkCount + " mạng. Nhấp đúp một dòng để phóng tới đối tượng.",
                headers, rows, footer) { ExportWithProgress = true };
            form.Grid.FitColumn(3); // cột Tên: đủ rộng cho tên cống/giếng
            var rh = new TnHost(host.Document, form);
            form.Grid.RowActivated += r => { if (r >= 0 && r < res.Issues.Count) rh.ZoomTo(res.Issues[r].X, res.Issues[r].Y); };
            ShowResult(ref _checkResult, form);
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
            if (Reuse(_scheduleForm, doc!)) return;
            if (!Lists(ed, out var nets, out var surfs, out _, out _)) return;

            HostInfo.ApplyThemeToUi();
            var form = new TnScheduleForm(nets, surfs, _lastSchedule);
            var host = new TnHost(doc!, form);
            form.RunRequested += input =>
            {
                if (!host.EnsureActive()) { form.SetStatus("Chuyển về bản vẽ " + host.Name + " rồi bấm lại."); return; }
                _lastSchedule = input;
                var res = RunSafe(ed, "YT_TN_THONGKE", () => ServiceRunner.Run(new PipeScheduleService(), input));
                if (res == null) { form.SetStatus("Không chạy được, xem thông báo trên dòng lệnh."); return; }
                foreach (var n in res.Notes) ed.WriteMessage("\n[YFaster] " + n);
                ShowScheduleResult(host, res);
                form.SetStatus(res.Pipes.Count + " cống, " + res.Structures.Count + " giếng. Bảng kết quả đã mở; \"Xuất Excel...\" ghi 3 sheet.");
            };
            Track(ref _scheduleForm, form);
        }

        private static void ShowScheduleResult(TnHost host, PipeScheduleResult res)
        {
            bool tr = res.Trench.Compute;
            string N(double? v, string f = "N2") => v.HasValue ? v.Value.ToString(f, Cu) : string.Empty;
            var headers = new List<string> { "Mạng", "Tên cống", "Từ giếng", "Đến giếng", "Cỡ", "Vật liệu", "D (mm)", "L (m)", "i (‰)", "CĐ đáy đầu (m)", "CĐ đáy cuối (m)", "CĐ đất đầu (m)", "CĐ đất cuối (m)", "Sâu đào đầu (m)", "Sâu đào cuối (m)" };
            if (tr) headers.AddRange(new[] { "B hào (m)", "V đào (m³)", "V đệm (m³)", "V ống (m³)", "V đắp trả (m³)" });
            headers.AddRange(new[] { "Chôn min (m)", "Chôn min C3D (m)", "Lệch (m)", "Mặt C3D", "Đốt (m)", "Số đốt nguyên", "Đốt lẻ (m)", "Tổng số đốt", "Style cống" });
            var rows = res.Pipes.Select(p =>
            {
                var r = new List<string>
                {
                    p.Network, p.Name, p.From, p.To, p.SizeName, p.Material, p.DiameterMm.ToString(Cu), N(p.Length), N(p.SlopePermille),
                    N(p.InvertUp, "0.000"), N(p.InvertDown, "0.000"), N(p.GroundUp, "0.000"), N(p.GroundDown, "0.000"), N(p.DepthUp), N(p.DepthDown),
                };
                if (tr) r.AddRange(new[] { N(p.TrenchWidth), N(p.CutVolume), N(p.BeddingVolume), N(p.PipeVolume), N(p.BackfillVolume) });
                r.AddRange(new[] { N(p.MinCover, "0.000"), N(p.C3dMinCover, "0.000"),
                    p.MinCoverOnRefSurface && p.MinCover.HasValue && p.C3dMinCover.HasValue ? (p.MinCover.Value - p.C3dMinCover.Value).ToString("0.000", Cu) : string.Empty,
                    p.C3dReferenceSurface, N(p.SegmentLength, "0.##"), p.SegmentWhole?.ToString(Cu) ?? string.Empty, N(p.SegmentRemainder),
                    p.SegmentTotal?.ToString(Cu) ?? string.Empty, p.StyleName });
                return (IReadOnlyList<string>)r;
            }).ToList();
            var sum = string.Join("; ", res.PipeSummary.Select(s => (s.SizeName.Length > 0 ? s.SizeName : "D" + s.DiameterMm) + " " + N(s.Length) + " m"));
            string footer = "Tổng " + N(res.TotalLength) + " m (" + sum + ") · " + res.Structures.Count + " giếng"
                            + (tr ? " · Đào " + N(res.TotalCut) + " m³, đệm " + N(res.TotalBedding) + " m³, đắp trả " + N(res.TotalBackfill) + " m³" : string.Empty);
            var form = new TableResultForm("Thống kê cống thoát nước",
                res.Pipes.Count + " cống, " + res.Structures.Count + " giếng. Thẻ Cống / Giếng / Tổng hợp; \"Xuất Excel...\" ghi 3 sheet CONG, GIENG, TONG HOP. Nhấp đúp để phóng tới đối tượng.",
                headers, rows, footer)
            {
                ExcelWorkbookFactory = () => PipeSchedule.ToWorkbook(res),
                ExportWithProgress = true,
            };
            form.Grid.FitColumn(1);
            var rh = new TnHost(host.Document, form);
            form.Grid.RowActivated += r =>
            {
                if (r < 0 || r >= res.Pipes.Count) return;
                var s = res.Structures.FirstOrDefault(x => x.Network == res.Pipes[r].Network && x.Name == res.Pipes[r].From);
                if (s != null) rh.ZoomTo(s.X, s.Y);
            };

            // Thẻ Giếng
            var gHeaders = new List<string> { "Mạng", "Tên giếng", "Loại", "X (Bắc)", "Y (Đông)", "CĐ nắp (m)", "CĐ đáy (m)", "CĐ tự nhiên (m)", "Chiều sâu (m)",
                "Số cống nối", "Cống ra D (mm)", "Cống ra CĐ đáy (m)", "Vào 1 D (mm)", "Vào 1 CĐ đáy (m)", "Vào 2 D (mm)", "Vào 2 CĐ đáy (m)",
                "Vào 3 D (mm)", "Vào 3 CĐ đáy (m)", "Style giếng", "Ghi chú" };
            var gRows = res.Structures.Select(s =>
            {
                var r = new List<string> { s.Network, s.Name, s.SizeName, N(s.Y, "N3"), N(s.X, "N3"), N(s.Rim, "0.000"), N(s.Sump, "0.000"), N(s.Ground, "0.000"),
                    N(s.Depth), s.PipeCount.ToString(Cu), s.Outlet?.DiameterMm.ToString(Cu) ?? string.Empty, N(s.Outlet?.Invert, "0.000") };
                for (int k = 0; k < 3; k++)
                {
                    var l = k < s.Inlets.Count ? s.Inlets[k] : null;
                    r.Add(l?.DiameterMm.ToString(Cu) ?? string.Empty);
                    r.Add(N(l?.Invert, "0.000"));
                }
                r.Add(s.StyleName);
                r.Add(s.Note);
                return (IReadOnlyList<string>)r;
            }).ToList();
            var gGrid = form.AddTab("Cống", "Giếng / hố ga", gHeaders, gRows);
            gGrid.FitColumn(1);
            gGrid.RowActivated += r =>
            {
                if (r >= 0 && r < res.Structures.Count) rh.ZoomTo(res.Structures[r].X, res.Structures[r].Y);
            };

            // Thẻ Tổng hợp (giống sheet TONG HOP)
            var tRows = new List<IReadOnlyList<string>>();
            foreach (var s in res.PipeSummary)
                tRows.Add(new[] { "Cống", s.SizeName, s.Material, "m", s.Count.ToString(Cu), N(s.Length) });
            foreach (var s in res.PipeSummary.Where(x => x.SegmentWhole > 0 || x.SegmentCut > 0))
            {
                tRows.Add(new[] { "Đốt cống nguyên" + (s.SegmentLength.HasValue ? " (đốt " + N(s.SegmentLength, "0.##") + " m)" : string.Empty),
                    s.SizeName, s.Material, "đốt", string.Empty, s.SegmentWhole.ToString(Cu) });
                if (s.SegmentCut > 0) tRows.Add(new[] { "Đốt cống lẻ (cắt tại công trình)", s.SizeName, s.Material, "đốt", string.Empty, s.SegmentCut.ToString(Cu) });
            }
            foreach (var s in res.StructureSummary)
                tRows.Add(new[] { "Giếng / hố ga", s.SizeName, string.Empty, "cái", s.Count.ToString(Cu), s.Count.ToString(Cu) });
            if (tr)
            {
                tRows.Add(new[] { "Đào hào", string.Empty, string.Empty, "m³", string.Empty, N(res.TotalCut) });
                tRows.Add(new[] { "Đệm đáy ống", string.Empty, string.Empty, "m³", string.Empty, N(res.TotalBedding) });
                tRows.Add(new[] { "Đắp trả hào", string.Empty, string.Empty, "m³", string.Empty, N(res.TotalBackfill) });
            }
            foreach (var n in res.Notes) tRows.Add(new[] { "Ghi chú: " + n, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty });
            form.AddTab("Cống", "Tổng hợp", new[] { "Hạng mục", "Cỡ / loại", "Vật liệu", "Đơn vị", "Số lượng", "Khối lượng" }, tRows).FitColumn(0);

            ShowResult(ref _scheduleResult, form);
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
            if (Reuse(_numberingForm, doc!)) return;
            if (!Lists(ed, out var nets, out _, out var aligns, out _)) return;

            HostInfo.ApplyThemeToUi();
            TnHost? host = null;
            Func<StructureNumberingInput, StructureNumberingResult> preview = i =>
            {
                if (host != null && !host.EnsureActive()) throw new InvalidOperationException("Chuyển về bản vẽ " + host.Name + " rồi bấm lại.");
                try
                {
                    return ServiceRunner.RunDetailed(new StructureNumberingService(), i, dryRun: true).Result;
                }
                catch (ServiceException ex)
                {
                    throw new InvalidOperationException(ex.Message, ex);
                }
            };
            // Tên giếng đọc lại mỗi lần (sau khi áp dụng, tên đã đổi)
            Func<string, IReadOnlyList<string>> structuresOf = n => StructureNames(doc!, n);
            var form = new TnNumberingForm(nets, aligns, structuresOf, preview, _lastNumbering);
            var h = new TnHost(doc!, form);
            host = h;
            form.ApplyRequested += input =>
            {
                _lastNumbering = input;
                var approved = form.LastPreview?.Items;
                h.InCommandContext(() =>
                {
                    // Hộp thoại không modal: bản vẽ có thể đã đổi (thêm/xóa/kéo/đổi tên giếng) sau lúc xem trước.
                    // Lập lại phương án; khác phương án đã duyệt thì KHÔNG ghi, hiện phương án mới để duyệt lại.
                    var now = RunSafe(ed, "YT_TN_GIENG", () => ServiceRunner.RunDetailed(new StructureNumberingService(), input, dryRun: true).Result);
                    if (now == null) return new NumberingOutcome(null, null);
                    if (!RenamePlanCompare.Same(approved, now.Items)) return new NumberingOutcome(null, now);
                    var res = RunSafe(ed, "YT_TN_GIENG", () => ServiceRunner.Run(new StructureNumberingService(), input));
                    if (res != null) ed.Regen();
                    return new NumberingOutcome(res, null);
                }, o =>
                {
                    if (o?.Changed != null)
                    {
                        form.ShowPreview(o.Changed);
                        form.SetStatus("Bản vẽ đã thay đổi sau lần xem trước: chưa đổi tên gì. Đây là phương án mới, kiểm tra rồi bấm Áp dụng lại.");
                        return;
                    }
                    var res = o?.Applied;
                    form.Applied(res == null
                        ? "Không đổi tên được, xem thông báo trên dòng lệnh."
                        : "Đã đổi tên " + res.ChangedCount + " đối tượng (Ctrl+Z trên bản vẽ để hoàn tác)."
                          + (res.StoppedAt.Length > 0 ? " Dừng tại giếng " + res.StoppedAt + " (đã đánh số trước)." : string.Empty)
                          + " Số bắt đầu đã chuyển sang " + res.NextNumber.ToString(Cu) + " cho tuyến/nhánh tiếp theo.", res != null, res?.NextNumber);
                });
            };
            form.PickAlignmentRequested += () => h.InCommandContext(() => PickName(ed, "Chọn tuyến (Alignment) trên mặt bằng: ", o => o is CivilDb.Alignment a ? a.Name : null),
                r => { if (r != null) form.SelectAlignment(r.Item2); else form.SetStatus("Chưa chọn được tuyến (Alignment)."); });
            form.PickStartRequested += () => h.InCommandContext(() => PickName(ed, "Chọn giếng đầu tuyến trên mặt bằng: ", o => o is CivilDb.Structure s ? s.Name : null),
                r => { if (r != null) form.SelectStart(r.Item1, r.Item2); else form.SetStatus("Chưa chọn được giếng (Structure)."); });
            form.ClearMarksRequested += net => h.InCommandContext(
                () => RunSafe(ed, "YT_TN_GIENG", () => ServiceRunner.Run(new StructureNumberingService(), new StructureNumberingInput { NetworkName = net, ClearNumberedMarks = true })),
                r => form.SetStatus(r != null && r.Notes.Count > 0 ? r.Notes[0] : "Không xóa được dấu, xem dòng lệnh."));
            Track(ref _numberingForm, form);
        }

        /// <summary>Pick một đối tượng; trả (tên mạng, tên) nếu đúng loại. Mạng chỉ có với giếng.</summary>
        private static Tuple<string, string>? PickName(Editor ed, string prompt, Func<Autodesk.AutoCAD.DatabaseServices.DBObject, string?> nameOf)
        {
            var r = ed.GetEntity(new PromptEntityOptions("\n" + prompt));
            if (r.Status != PromptStatus.OK) return null;
            using (ed.Document.LockDocument())
            using (var tr = ed.Document.TransactionManager.StartTransaction())
            {
                var o = tr.GetObject(r.ObjectId, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead);
                string? name = nameOf(o);
                string net = string.Empty;
                if (o is CivilDb.Structure s && !s.NetworkId.IsNull && tr.GetObject(s.NetworkId, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) is CivilDb.Network n)
                    net = n.Name;
                tr.Commit();
                return name == null ? null : Tuple.Create(net, name);
            }
        }

        private sealed class NumberingOutcome
        {
            public NumberingOutcome(StructureNumberingResult? applied, StructureNumberingResult? changed)
            {
                Applied = applied;
                Changed = changed;
            }

            /// <summary>Kết quả đã ghi (null = lỗi hoặc không ghi).</summary>
            public StructureNumberingResult? Applied { get; }

            /// <summary>Phương án mới khi bản vẽ đã đổi sau lúc xem trước (không ghi gì).</summary>
            public StructureNumberingResult? Changed { get; }
        }

        // ---------- dùng chung ----------

        /// <summary>Hộp thoại của lệnh đang mở: cùng bản vẽ thì đưa lên trước (trả true); khác bản vẽ thì đóng để mở lại cho bản vẽ hiện hành.</summary>
        internal static bool Reuse(System.Windows.Forms.Form? form, Document doc)
        {
            if (form == null || form.IsDisposed) return false;
            if (form.Tag is TnHost h && h.Document == doc)
            {
                form.WindowState = System.Windows.Forms.FormWindowState.Normal;
                form.Activate();
                return true;
            }
            form.Close();
            return false;
        }

        internal static void Track(ref System.Windows.Forms.Form? slot, System.Windows.Forms.Form form)
        {
            slot = form;
            AcApp.ShowModelessDialog(form);
        }

        /// <summary>Hiện bảng kết quả không modal; bảng cũ của cùng lệnh đóng lại (tránh chồng nhiều cửa sổ).</summary>
        internal static void ShowResult(ref System.Windows.Forms.Form? slot, TableResultForm form)
        {
            if (slot != null && !slot.IsDisposed) slot.Close();
            slot = form;
            AcApp.ShowModelessDialog(form);
        }

        private static List<string> StructureNames(Document doc, string network)
        {
            try
            {
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var ctx = new AcadServiceContext(doc, tr, true);
                    var snap = TnReader.Read(ctx, new[] { network }, null, 0);
                    tr.Abort();
                    return snap.Structures.Select(s => s.Name).OrderBy(n => n, NaturalComparer.Instance).ToList();
                }
            }
            catch (System.Exception ex)
            {
                Log.Error("Đọc tên giếng thất bại", ex);
                return new List<string>();
            }
        }

        internal static T? RunSafe<T>(Editor ed, string command, Func<T> run) where T : class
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
                using (ed.Document.LockDocument())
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
    /// Gắn hộp thoại không modal với bản vẽ đã mở nó: đóng bản vẽ thì đóng hộp thoại; thao tác chỉ chạy khi bản vẽ đó đang hiện hành;
    /// thao tác ghi chạy trong ngữ cảnh lệnh (ExecuteInCommandContextAsync) để là một nhóm Undo.
    /// </summary>
    internal sealed class TnHost
    {
        private readonly System.Windows.Forms.Form _owner;

        public TnHost(Document doc, System.Windows.Forms.Form owner)
        {
            Document = doc;
            _owner = owner;
            owner.Tag = this;
            DocumentCollectionEventHandler onClose = (s, e) =>
            {
                if (e.Document == doc && !owner.IsDisposed) owner.Close();
            };
            AcApp.DocumentManager.DocumentToBeDestroyed += onClose;
            owner.FormClosed += (s, e) => AcApp.DocumentManager.DocumentToBeDestroyed -= onClose;
        }

        public Document Document { get; }

        public string Name => Path.GetFileName(Document.Name);

        /// <summary>Bản vẽ của hộp thoại có đang hiện hành không; không thì báo người dùng.</summary>
        public bool EnsureActive()
        {
            if (AcApp.DocumentManager.MdiActiveDocument == Document) return true;
            System.Windows.Forms.MessageBox.Show(_owner, "Hộp thoại đang làm việc với bản vẽ " + Name
                + ". Chuyển về bản vẽ đó, hoặc đóng hộp thoại rồi gọi lại lệnh trên bản vẽ đang mở.", "YFaster",
                System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Information);
            return false;
        }

        public void ZoomTo(double x, double y)
        {
            if (!EnsureActive()) return;
            TnCommands.ZoomTo(Document.Editor, x, y);
        }

        /// <summary>Chạy <paramref name="work"/> trong ngữ cảnh lệnh của bản vẽ; <paramref name="done"/> luôn được gọi đúng một lần (null khi lỗi).</summary>
        public void InCommandContext<T>(Func<T?> work, Action<T?> done) where T : class
        {
            if (!EnsureActive()) { done(null); return; }
            bool called = false;
            void Finish(T? result)
            {
                if (called) return;
                called = true;
                try { done(result); }
                catch (System.Exception ex) { Log.Error("Thoát nước: cập nhật hộp thoại sau thao tác thất bại", ex); }
            }
            try
            {
                _ = AcApp.DocumentManager.ExecuteInCommandContextAsync(_ =>
                {
                    T? result = null;
                    try { result = work(); }
                    catch (System.Exception ex)
                    {
                        Log.Error("Thoát nước: thao tác từ hộp thoại thất bại", ex);
                        Document.Editor.WriteMessage("\n[YFaster] Lỗi: " + ex.Message);
                    }
                    Finish(result);
                    return Task.CompletedTask;
                }, null);
            }
            catch (System.Exception ex)
            {
                // AutoCAD đang chạy lệnh khác (ngữ cảnh lệnh không sẵn sàng)
                Log.Error("Thoát nước: không vào được ngữ cảnh lệnh", ex);
                System.Windows.Forms.MessageBox.Show(_owner, "AutoCAD đang bận lệnh khác. Nhấn Esc trên bản vẽ để kết thúc lệnh rồi bấm lại.\n" + ex.Message,
                    "YFaster", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Information);
                Finish(null);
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

        /// <summary>Cách nối cống đã chọn theo tên mạng, nhớ giữa các phiên: %LOCALAPPDATA%\YFaster\tn-noi-cong.json.</summary>
        public static string JoinPrefsPath => Path.Combine(Path.GetDirectoryName(StandardsProvider.OverridePath) ?? string.Empty, "tn-noi-cong.json");

        private static List<TnNetworkJoin> LoadJoins()
        {
            try
            {
                if (!File.Exists(JoinPrefsPath)) return new List<TnNetworkJoin>();
                return JsonDto.Deserialize<TnJoinPrefs>(File.ReadAllText(JoinPrefsPath)).Items ?? new List<TnNetworkJoin>();
            }
            catch (System.Exception ex)
            {
                Log.Error("Không đọc được " + JoinPrefsPath, ex);
                return new List<TnNetworkJoin>();
            }
        }

        /// <summary>Tham số lần trước + cách nối đã lưu cho các mạng chưa có trong tham số đó.</summary>
        public static PipeCheckInput WithSavedJoins(PipeCheckInput? last)
        {
            var input = last ?? new PipeCheckInput();
            foreach (var j in LoadJoins())
                if (j != null && !input.JoinMethods.Any(x => string.Equals(x.NetworkName, j.NetworkName, StringComparison.OrdinalIgnoreCase)))
                    input.JoinMethods.Add(j);
            return input;
        }

        public static void SaveJoins(IEnumerable<TnNetworkJoin>? joins)
        {
            try
            {
                var all = LoadJoins();
                foreach (var j in joins ?? Enumerable.Empty<TnNetworkJoin>())
                {
                    all.RemoveAll(x => string.Equals(x.NetworkName, j.NetworkName, StringComparison.OrdinalIgnoreCase));
                    all.Add(j);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(JoinPrefsPath)!);
                File.WriteAllText(JoinPrefsPath, JsonDto.Serialize(new TnJoinPrefs { Items = all }), new UTF8Encoding(false));
            }
            catch (System.Exception ex)
            {
                Log.Error("Không lưu được " + JoinPrefsPath, ex);
            }
        }

        internal sealed class TnJoinPrefs
        {
            public List<TnNetworkJoin> Items { get; set; } = new List<TnNetworkJoin>();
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
