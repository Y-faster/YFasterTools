using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Civil3D.KhaoSat;
using YFaster.Core;
using YFaster.Core.GiaoThong;
using YFaster.Core.Services;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using CivilDb = Autodesk.Civil.DatabaseServices;

[assembly: CommandClass(typeof(YFaster.Civil3D.GiaoThong.GiaoThongCommands))]

namespace YFaster.Civil3D.GiaoThong
{
    /// <summary>
    /// Lệnh giao diện nhóm Giao thông GĐ2: rải cọc (nhiều tuyến), xuất bảng tọa độ cọc, bảng yếu tố cong.
    /// Mọi hộp thoại không modal (quy tắc Yan 17/12/2026): vẫn thao tác được bản vẽ khi hộp thoại mở; thao tác ghi bản vẽ
    /// chạy qua <c>ExecuteInCommandContextAsync</c> (khóa bản vẽ, một nhóm Undo, chọn được đối tượng trên màn hình).
    /// </summary>
    public sealed class GiaoThongCommands
    {
        private static readonly CultureInfo Cu = CultureInfo.CurrentCulture;

        // Tham số lần chạy trước trong phiên làm việc (không ghi ra đĩa).
        private static StakeoutInput _lastStakeout = new StakeoutInput();
        private static StakeExportInput _lastExport = new StakeExportInput();

        // Mỗi lệnh một hộp thoại đang mở; gọi lại lệnh thì đưa hộp thoại lên trước.
        private static StakeoutForm? _stakeoutForm;
        private static StakeExportForm? _exportForm;
        private static Host? _stakeoutHost, _exportHost;

        [CommandMethod("YT_GT_COC", CommandFlags.UsePickSet)]
        [RibbonCommand(Discipline.GiaoThong, "Rải\ncọc", Glyph = "K", Order = 20,
            TooltipTitle = "Rải cọc (một hoặc nhiều tuyến)",
            Tooltip = "Rải cọc Km, H, TĐ/NĐ/P/NC/TC, cọc chi tiết, cọc bổ sung thành Sample Line Civil 3D (style, label style từ template) cho nhiều tuyến cùng lúc. Chọn tuyến trong bảng hoặc trên màn hình; bảng hiện tuyến nào chưa rải.",
            Description = "Rải cọc trên các tuyến Alignments (mỗi tuyến: trắc dọc ProfileName, nhóm SampleLineGroupName, mặc định \"<tuyến> - Cọc\"): "
                + "cọc Km (bội 1000 m), H1..H9 (bội 100 m), cọc chủ yếu đường cong TĐn/NĐn/Pn/NCn/TCn (n = số đỉnh), đầu/cuối tuyến, cọc chi tiết "
                + "theo bội số DetailInterval trên đoạn thẳng và CurveInterval trong cong (tên DetailPrefix + số thứ tự), cọc bổ sung ExtraStakes "
                + "(mỗi cọc ghi tuyến). Cọc trùng lý trình (≤ 5 mm) gộp, giữ tên ưu tiên Km > H > đường cong > bổ sung > đầu/cuối > chi tiết. "
                + "Mỗi cọc một Sample Line (tên = tên cọc, bề rộng SwathLeft/SwathRight), style SampleLineStyleName; nhãn nhóm theo LabelStyleName "
                + "(rải lại thì đổi nhãn đang có sang style mới; bỏ trống = xóa nhãn); lấy mẫu mặt SurfaceName nếu SampleSurface. ReplaceOld xóa "
                + "Sample Line do YFaster tạo trước đó trong nhóm, giữ Sample Line người dùng vẽ tay. Tuyến lỗi bị bỏ, tuyến khác vẫn rải. "
                + "Không xuất Excel: dùng YT_GT_BANGCOC sau khi chốt cọc. Chưa xét phương trình lý trình (station equation).",
            Access = CommandAccess.Write,
            Service = typeof(StakeoutService))]
        public void RaiCoc()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var picked = PickedAlignmentNames(ed, doc!.Database);

            if (_stakeoutForm != null && !_stakeoutForm.IsDisposed)
            {
                if (_stakeoutHost?.Document == doc)
                {
                    // Gọi lại lệnh: đọc lại bản vẽ (có thể vừa thêm tuyến, rải cọc bằng cách khác) rồi chọn thêm tuyến chọn sẵn
                    _stakeoutForm.Reload();
                    _stakeoutForm.CheckAlignments(picked);
                    _stakeoutForm.Activate();
                    return;
                }
                _stakeoutForm.Close(); // hộp thoại của bản vẽ khác: mở lại cho bản vẽ đang làm
            }

            var host = new Host(doc);
            StakeoutFormChoices first;
            try { first = host.LoadChoices(); }
            catch (ServiceException ex) { ed.WriteMessage("\n[YFaster] " + ex.Message); return; }
            catch (System.Exception ex)
            {
                Log.Error("Giao thông: đọc bản vẽ thất bại", ex);
                ed.WriteMessage("\n[YFaster] Không đọc được tuyến trong bản vẽ: " + ex.Message);
                return;
            }
            if (first.Alignments.Count == 0)
            {
                ed.WriteMessage("\n[YFaster] Bản vẽ không có tuyến (Alignment) nào.");
                return;
            }

            var initial = Clone(_lastStakeout);
            // Tuyến chọn sẵn thay cho tuyến lần trước
            if (picked.Count > 0) initial.Alignments = picked.Select(n => new StakeoutTarget { AlignmentName = n }).ToList();
            HostInfo.ApplyThemeToUi();
            StakeoutForm form;
            try { form = new StakeoutForm(host, initial, first); }
            catch (System.Exception ex)
            {
                Log.Error("YT_GT_COC: mở hộp thoại thất bại", ex);
                ed.WriteMessage("\n[YFaster] Không mở được hộp thoại rải cọc: " + ex.Message);
                return;
            }
            host.Owner = form;
            form.ZoomRequested += (al, sta) =>
            {
                var w = double.IsNaN(sta) ? AlignmentZoom.Extents(doc!, al) : AlignmentZoom.AtStation(doc!, al, sta);
                if (w != null) UiHost.ZoomWindow(doc!, form, w[0], w[1], w[2], w[3]);
                else if (!double.IsNaN(sta)) ed.WriteMessage("\n[YFaster] Lý trình " + sta.ToString("0.00", Cu) + " nằm ngoài tuyến " + al + ".");
            };
            form.FormClosed += (s, e) =>
            {
                if (form.LastInput != null)
                {
                    // Nhớ tham số, không nhớ tuyến đã rải: mở lại không chọn sẵn tuyến cũ (tránh rải đè cọc đã chốt)
                    _lastStakeout = Clone(form.LastInput);
                    _lastStakeout.Alignments.Clear();
                    _lastStakeout.ExtraStakes.Clear();
                }
                if (_stakeoutForm == form) { _stakeoutForm = null; _stakeoutHost = null; }
            };
            _stakeoutForm = form;
            _stakeoutHost = host;
            AcApp.ShowModelessDialog(form);
        }

        [CommandMethod("YT_GT_BANGCOC", CommandFlags.UsePickSet)]
        [RibbonCommand(Discipline.GiaoThong, "Xuất bảng\ntọa độ cọc", Glyph = "X", Order = 25,
            TooltipTitle = "Xuất bảng tọa độ cọc (sau khi chốt cọc)",
            Tooltip = "Đọc Sample Line đã chốt của các tuyến (kể cả cọc dời, đổi tên, thêm tay; tuyến nút giao), lập bảng tọa độ + cao độ TN/TK và xuất một tệp Excel: sheet TỔNG HỢP và mỗi tuyến một sheet.",
            Description = "Xuất bảng tọa độ cọc của các tuyến Alignments từ Sample Line hiện có trong nhóm SampleLineGroupName (bỏ trống = nhóm cọc "
                + "do YT_GT_COC tạo, không có thì nhóm đầu tiên). Mỗi Sample Line một cọc: tên (tên cọc YFaster hoặc tên Sample Line nếu đã đổi), "
                + "lý trình, khoảng cách lẻ/cộng dồn, X (Bắc), Y (Đông) tại tim tuyến, cao độ tự nhiên từ mặt SurfaceName, cao độ thiết kế từ trắc "
                + "dọc ProfileName (null = trắc dọc đã dùng khi rải), đào/đắp. Alignments rỗng = mọi tuyến có nhóm Sample Line. ExcelPath: ghi .xlsx "
                + "(TỔNG HỢP + mỗi tuyến một sheet). Chỉ đọc bản vẽ.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(StakeExportService))]
        public void BangCoc()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var picked = PickedAlignmentNames(ed, doc!.Database);

            if (_exportForm != null && !_exportForm.IsDisposed)
            {
                if (_exportHost?.Document == doc)
                {
                    _exportForm.Reload();
                    _exportForm.CheckAlignments(picked);
                    _exportForm.Activate();
                    return;
                }
                _exportForm.Close();
            }

            var host = new Host(doc);
            StakeoutFormChoices first;
            try { first = host.LoadChoices(); }
            catch (ServiceException ex) { ed.WriteMessage("\n[YFaster] " + ex.Message); return; }
            catch (System.Exception ex)
            {
                Log.Error("Giao thông: đọc bản vẽ thất bại", ex);
                ed.WriteMessage("\n[YFaster] Không đọc được tuyến trong bản vẽ: " + ex.Message);
                return;
            }
            if (first.Alignments.Count == 0)
            {
                ed.WriteMessage("\n[YFaster] Bản vẽ không có tuyến (Alignment) nào.");
                return;
            }

            var initial = YFaster.Core.Json.JsonDto.Deserialize<StakeExportInput>(YFaster.Core.Json.JsonDto.Serialize(_lastExport));
            if (picked.Count > 0) initial.Alignments = picked.Select(n => new StakeExportTarget { AlignmentName = n }).ToList();
            HostInfo.ApplyThemeToUi();
            StakeExportForm form;
            try { form = new StakeExportForm(host, initial, first); }
            catch (System.Exception ex)
            {
                Log.Error("YT_GT_BANGCOC: mở hộp thoại thất bại", ex);
                ed.WriteMessage("\n[YFaster] Không mở được hộp thoại xuất bảng: " + ex.Message);
                return;
            }
            host.Owner = form;
            form.ZoomRequested += al =>
            {
                var w = AlignmentZoom.Extents(doc!, al);
                if (w != null) UiHost.ZoomWindow(doc!, form, w[0], w[1], w[2], w[3]);
            };
            form.FormClosed += (s, e) =>
            {
                if (form.LastInput != null) _lastExport = form.LastInput;
                if (_exportForm == form) { _exportForm = null; _exportHost = null; }
            };
            _exportForm = form;
            _exportHost = host;
            AcApp.ShowModelessDialog(form);
        }

        [CommandMethod("YT_GT_CONG", CommandFlags.UsePickSet)]
        [RibbonCommand(Discipline.GiaoThong, "Bảng yếu tố\ncong", Glyph = "R", Order = 30,
            TooltipTitle = "Bảng yếu tố đường cong nằm",
            Tooltip = "Lập bảng đỉnh Đ1, Đ2...: góc chuyển hướng α, R, chuyển tiếp, T, P, K, lý trình TĐ/P/TC/đỉnh, tọa độ đỉnh. Chọn tuyến hoặc Enter = mọi tuyến.",
            Description = "Đọc hình học tuyến (cung tròn, chuyển tiếp, đoạn thẳng), gom chuyển tiếp – cung – chuyển tiếp thành từng đỉnh và tính: "
                + "hướng rẽ, góc chuyển hướng α (độ-phút-giây), R, chiều dài chuyển tiếp đầu/cuối, tiếp tuyến T (T1/T2 nếu không đối xứng), "
                + "phân cự P, chiều dài đường cong K (kể cả chuyển tiếp), lý trình TĐ, NĐ, P, NC, TC, lý trình đỉnh (TĐ + T), tọa độ đỉnh X (Bắc) "
                + "Y (Đông). Đỉnh = giao hai tiếp tuyến tại TĐ và TC. AlignmentNames rỗng = mọi tuyến; ExcelPath ghi .xlsx mỗi tuyến một sheet. "
                + "Chỉ đọc.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(CurveTableService))]
        public void BangCong()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;

            var input = new CurveTableInput();
            var picked = PickedAlignmentNames(ed, doc!.Database);
            if (picked.Count == 0)
            {
                var o = new PromptEntityOptions("\nChọn tuyến (Enter = mọi tuyến): ") { AllowNone = true };
                o.SetRejectMessage("\nĐối tượng không phải tuyến (Alignment).");
                o.AddAllowedClass(typeof(CivilDb.Alignment), false);
                var r = ed.GetEntity(o);
                if (r.Status == PromptStatus.OK)
                {
                    string? n = NameOf(doc.Database, r.ObjectId);
                    if (n != null) picked.Add(n);
                }
                else if (r.Status != PromptStatus.None) return;
            }
            input.AlignmentNames.AddRange(picked);

            var res = KhaoSatCommands.Run(ed, "YT_GT_CONG", () => ServiceRunner.Run(new CurveTableService(), input));
            if (res == null) return;
            if (res.Curves.Count == 0)
            {
                ed.WriteMessage("\n[YFaster] Không có đường cong nào.");
                return;
            }

            HostInfo.ApplyThemeToUi();
            // Không modal: xem bảng song song với bản vẽ; form tự hủy khi đóng
            var form = new TableResultForm("Bảng yếu tố cong",
                       res.AlignmentCount + " tuyến. α góc chuyển hướng, T tiếp tuyến, P phân cự, K chiều dài cong (kể cả chuyển tiếp).",
                       CurveTable.Headers, CurveTable.Rows(res.Curves, Cu), res.Curves.Count + " đường cong")
            {
                ExcelWorkbookFactory = () => CurveTable.ToWorkbook(res),
            };
            // Nhấp đúp dòng: phóng tới đường cong (khung TĐ–TC trên tuyến; thiếu thì quanh đỉnh).
            ResultDialogs.ZoomOnRow(form.Grid, form, i =>
            {
                if (i < 0 || i >= res.Curves.Count) return null;
                var c = res.Curves[i];
                double half = Math.Max(25, (c.StationTC - c.StationTD) / 2);
                return AlignmentZoom.AtStation(doc!, c.AlignmentName, c.StationMid, half)
                       ?? (c.PIEasting.HasValue && c.PINorthing.HasValue
                           ? new[] { c.PIEasting.Value - half, c.PINorthing.Value - half, c.PIEasting.Value + half, c.PINorthing.Value + half }
                           : null);
            });
            UiHost.Show(form);
        }

        // ---------- phía AutoCAD của hộp thoại không modal ----------

        /// <summary>Gắn với bản vẽ lúc mở hộp thoại; mọi thao tác chạy trong ngữ cảnh lệnh của bản vẽ đó.</summary>
        private sealed class Host : IStakeoutHost, IStakeExportHost
        {
            private readonly Document _doc;

            public Host(Document doc)
            {
                _doc = doc;
            }

            public Document Document => _doc;

            private System.Windows.Forms.Form? _owner;

            /// <summary>Hộp thoại dùng host này. Đóng bản vẽ thì đóng hộp thoại (không để hộp thoại trỏ vào bản vẽ đã đóng).</summary>
            public System.Windows.Forms.Form? Owner
            {
                get => _owner;
                set
                {
                    _owner = value;
                    if (value == null) return;
                    DocumentCollectionEventHandler onClose = (s, e) =>
                    {
                        if (e.Document == _doc && !value.IsDisposed) value.Close();
                    };
                    AcApp.DocumentManager.DocumentToBeDestroyed += onClose;
                    value.FormClosed += (s, e) => AcApp.DocumentManager.DocumentToBeDestroyed -= onClose;
                }
            }

            public StakeoutFormChoices LoadChoices()
            {
                var choices = new StakeoutFormChoices { DocumentName = Path.GetFileName(_doc.Name) };
                using (_doc.LockDocument())
                using (var tr = _doc.TransactionManager.StartTransaction())
                {
                    var ctx = new AcadServiceContext(_doc, tr, true);
                    foreach (var a in AlignmentReader.All(ctx))
                    {
                        choices.Alignments.Add(a.Name);
                        choices.Profiles[a.Name] = AlignmentReader.ProfileNames(tr, a);
                        choices.Groups[a.Name] = AlignmentReader.SampleLineGroupNames(tr, a);
                        choices.Status[a.Name] = AlignmentReader.StakeStatus(tr, a);
                        var g = AlignmentReader.FindGroup(tr, a, null);
                        var gx = g == null ? null : StakeXData.ReadGroup(g);
                        if (gx != null)
                        {
                            choices.StakeGroups[a.Name] = g!.Name;
                            choices.LastProfiles[a.Name] = gx.Value.Profile;
                        }
                    }
                    choices.Surfaces.AddRange(CivilHelpers.SurfaceNames(ctx));
                    var civil = CivilHelpers.CivilDoc(ctx);
                    choices.SampleLineStyles.AddRange(AlignmentReader.StyleNames(tr, civil.Styles.SampleLineStyles));
                    choices.LabelStyles.AddRange(AlignmentReader.StyleNames(tr, civil.Styles.LabelStyles.SampleLineLabelStyles.LabelStyles));
                    var lt = (LayerTable)tr.GetObject(_doc.Database.LayerTableId, OpenMode.ForRead);
                    foreach (ObjectId id in lt)
                        if (tr.GetObject(id, OpenMode.ForRead) is LayerTableRecord l && !l.IsErased) choices.Layers.Add(l.Name);
                    choices.Layers.Sort(StringComparer.CurrentCultureIgnoreCase);
                    tr.Abort();
                }
                return choices;
            }

            public void PickAlignments(Action<IReadOnlyList<string>> done)
            {
                InCommandContext(() =>
                {
                    var names = new List<string>();
                    Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView();
                    var o = new PromptSelectionOptions { MessageForAdding = "\nChọn các tuyến (Alignment), Enter để xong: " };
                    var r = _doc.Editor.GetSelection(o);
                    if (r.Status == PromptStatus.OK && r.Value != null)
                        foreach (var id in r.Value.GetObjectIds())
                        {
                            string? n = NameOf(_doc.Database, id);
                            if (n != null && !names.Contains(n, StringComparer.OrdinalIgnoreCase)) names.Add(n);
                        }
                    return names;
                }, names => done(names ?? new List<string>()));
            }

            public void Run(StakeoutInput input, Action<string?> done)
            {
                InCommandContext(() =>
                {
                    var service = new StakeoutService();
                    StakeoutBatchResult? res;
                    using (var p = GtProgressDialog.Start("Rải cọc", Owner))
                    {
                        service.Progress = (i, n, name) => p.Step("Tuyến " + (i + 1) + "/" + n + ": " + name, i, n, 0, 100);
                        res = KhaoSatCommands.Run(_doc.Editor, "YT_GT_COC", () => ServiceRunner.Run(service, input));
                    }
                    string? log = WriteStakeoutLog(input, res, service.Diagnostics);
                    if (res == null) return null;
                    _doc.Editor.Regen();
                    var names = input.EffectiveTargets().Select(t => t.AlignmentName).ToList();
                    var rows = StakeoutReportForm.Rows(res, names);
                    int ok = rows.Count(r => r.Status == StakeoutReportForm.StatusOk);
                    // Bảng kết quả từng tuyến (không modal): thấy ngay tuyến nào lỗi, vì sao
                    if (names.Count > 1 || ok < rows.Count)
                    {
                        HostInfo.ApplyThemeToUi();
                        AcApp.ShowModelessDialog(new StakeoutReportForm(res, names, log));
                    }
                    string s = "Đạt " + ok + "/" + names.Count + " tuyến: " + res.StakeCount + " cọc, tạo " + res.CreatedCount + " Sample Line.";
                    if (ok < rows.Count) s += " Tuyến lỗi xem bảng kết quả.";
                    return s;
                }, done);
            }

            public void FindJunctions(StakeoutInput input, Action<JunctionPreview?> done)
            {
                InCommandContext(() =>
                {
                    var preview = new JunctionPreview();
                    using (_doc.LockDocument())
                    using (var tr = _doc.TransactionManager.StartTransaction())
                    {
                        var ctx = new AcadServiceContext(_doc, tr, true);
                        preview.Stakes.AddRange(JunctionReader.Find(ctx, input, input.EffectiveTargets().Select(t => t.AlignmentName), preview.Notes));
                        tr.Abort();
                    }
                    foreach (var n in preview.Notes) _doc.Editor.WriteMessage("\n[YFaster] " + n);
                    return preview;
                }, done);
            }

            public void PickStations(IReadOnlyList<string> alignments, Action<IReadOnlyList<ExtraStake>> done)
            {
                InCommandContext(() =>
                {
                    var list = new List<ExtraStake>();
                    Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView();
                    var wanted = new HashSet<string>(alignments ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
                    while (true)
                    {
                        var o = new PromptPointOptions("\nBấm điểm đặt cọc bổ sung (Enter để xong): ") { AllowNone = true };
                        var r = _doc.Editor.GetPoint(o);
                        if (r.Status != PromptStatus.OK) break;
                        var p = r.Value.TransformBy(_doc.Editor.CurrentUserCoordinateSystem);
                        using (var tr = _doc.TransactionManager.StartTransaction())
                        {
                            var ctx = new AcadServiceContext(_doc, tr, true);
                            (string Name, double Sta, double Off)? best = null;
                            foreach (var al in AlignmentReader.All(ctx))
                            {
                                if (wanted.Count > 0 && !wanted.Contains(al.Name)) continue;
                                if (al.AlignmentType != CivilDb.AlignmentType.Centerline && al.AlignmentType != CivilDb.AlignmentType.Rail) continue;
                                double sta = 0, off = 0;
                                try { al.StationOffset(p.X, p.Y, ref sta, ref off); }
                                catch (System.Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Autodesk.AutoCAD.Runtime.Exception) { continue; }
                                if (!best.HasValue || Math.Abs(off) < Math.Abs(best.Value.Off)) best = (al.Name, sta, off);
                            }
                            tr.Abort();
                            if (!best.HasValue)
                            {
                                _doc.Editor.WriteMessage("\n[YFaster] Điểm nằm ngoài phạm vi lý trình của các tuyến" + (wanted.Count > 0 ? " đã chọn" : string.Empty) + ".");
                                continue;
                            }
                            list.Add(new ExtraStake { AlignmentName = best.Value.Name, Station = Math.Round(best.Value.Sta, 3),
                                                      Note = "lấy trên màn hình, lệch " + best.Value.Off.ToString("0.00") + " m" });
                            _doc.Editor.WriteMessage("\n[YFaster] " + best.Value.Name + ": lý trình " + StationFormatter.Format(best.Value.Sta) + ".");
                        }
                    }
                    return list;
                }, r => done(r ?? new List<ExtraStake>()));
            }

            public void Export(StakeExportInput input, Action<string?> done)
            {
                InCommandContext(() =>
                {
                    string path = input.ExcelPath ?? string.Empty;
                    var run = YFaster.Core.Json.JsonDto.Deserialize<StakeExportInput>(YFaster.Core.Json.JsonDto.Serialize(input));
                    run.ExcelPath = null; // ghi tệp ở đây để có thanh tiến trình và hỏi mở tệp
                    var service = new StakeExportService();
                    StakeExportResult? res;
                    using (var p = GtProgressDialog.Start("Xuất bảng tọa độ cọc", Owner))
                    {
                        service.Progress = (i, n, name) => p.Step("Đọc cọc tuyến " + (i + 1) + "/" + n + ": " + name, i, n, 0, 100);
                        res = KhaoSatCommands.Run(_doc.Editor, "YT_GT_BANGCOC", () => ServiceRunner.Run(service, run));
                    }
                    if (res == null) return null;
                    if (res.Alignments.Count == 0) return "Không có tuyến nào có cọc để xuất.";
                    string summary = res.Alignments.Count + " tuyến, " + res.StakeCount + " cọc";
                    if (!GtExcelExport.SaveWithProgress(Owner, path, () => StakeTable.ToWorkbook(res.Alignments), summary, "Xuất bảng tọa độ cọc"))
                        return null;
                    return "Đang ghi " + summary + " ra " + path + " (xong sẽ hỏi mở tệp).";
                }, done);
            }

            /// <summary>
            /// Chạy <paramref name="work"/> trong ngữ cảnh lệnh của bản vẽ (gọi từ nút của hộp thoại không modal), rồi gọi
            /// <paramref name="done"/> với kết quả (null nếu lỗi). Bản vẽ khác đang mở hoặc AutoCAD đang bận lệnh khác: báo và trả null.
            /// </summary>
            private void InCommandContext<T>(Func<T?> work, Action<T?> done) where T : class
            {
                var dm = AcApp.DocumentManager;
                if (dm.MdiActiveDocument != _doc)
                {
                    System.Windows.Forms.MessageBox.Show(Owner, "Hộp thoại đang làm việc với bản vẽ " + Path.GetFileName(_doc.Name)
                        + ". Chuyển về bản vẽ đó, hoặc đóng hộp thoại rồi gọi lại lệnh trên bản vẽ đang mở.", "YFaster",
                        System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Information);
                    done(null);
                    return;
                }
                bool called = false;
                void Finish(T? result)
                {
                    if (called) return;
                    called = true;
                    try
                    {
                        done(result);
                    }
                    catch (System.Exception ex)
                    {
                        Log.Error("Giao thông: cập nhật hộp thoại sau thao tác thất bại", ex);
                    }
                }

                try
                {
                    // Kết quả (ExecutionResult) không cần chờ: mọi lỗi của work đã bắt bên trong và Finish luôn được gọi
                    _ = dm.ExecuteInCommandContextAsync(_ =>
                    {
                        T? result = null;
                        try
                        {
                            result = work();
                        }
                        catch (System.Exception ex)
                        {
                            Log.Error("Giao thông: thao tác từ hộp thoại thất bại", ex);
                            _doc.Editor.WriteMessage("\n[YFaster] Lỗi: " + ex.Message);
                        }
                        Finish(result);
                        return Task.CompletedTask;
                    }, null);
                }
                catch (System.Exception ex)
                {
                    // AutoCAD đang chạy lệnh khác (ngữ cảnh lệnh không sẵn sàng)
                    Log.Error("Giao thông: không vào được ngữ cảnh lệnh", ex);
                    System.Windows.Forms.MessageBox.Show(Owner, "AutoCAD đang bận lệnh khác. Nhấn Esc trên bản vẽ để kết thúc lệnh rồi bấm lại.\n" + ex.Message,
                        "YFaster", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Information);
                    Finish(null);
                }
            }
        }

        // ---------- dùng chung ----------

        /// <summary>Các tuyến trong tập chọn sẵn (PICKFIRST); xóa tập chọn sẵn khi đã dùng.</summary>
        private static List<string> PickedAlignmentNames(Editor ed, Database db)
        {
            var sel = ed.SelectImplied();
            if (sel.Status != PromptStatus.OK || sel.Value == null) return new List<string>();
            var names = sel.Value.GetObjectIds().Select(id => NameOf(db, id)).Where(n => n != null).Select(n => n!)
                           .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (names.Count > 0) ed.SetImpliedSelection(new ObjectId[0]);
            return names;
        }

        private static string? NameOf(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                return tr.GetObject(id, OpenMode.ForRead) is CivilDb.Alignment a ? a.Name : null;
        }

        /// <summary>
        /// Ghi %LOCALAPPDATA%\YFaster\YT_GT_COC.log (ghi đè mỗi lần): tham số, kết quả và ghi chú từng tuyến, lỗi Civil 3D từng cọc.
        /// Dùng chẩn đoán khi Civil 3D từ chối tạo Sample Line. Lỗi ghi tệp bị bỏ qua (trả null).
        /// </summary>
        private static string? WriteStakeoutLog(StakeoutInput input, StakeoutBatchResult? res, List<string> diagnostics)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YFaster");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "YT_GT_COC.log");
                var sb = new StringBuilder();
                sb.AppendLine("YT_GT_COC " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | Civil 3D " + AcApp.Version);
                sb.AppendLine("Tham số: " + YFaster.Core.Json.JsonDto.Serialize(input));
                if (res == null) sb.AppendLine("Lệnh lỗi trước khi rải (xem dòng lệnh).");
                else
                {
                    foreach (var a in res.Alignments)
                    {
                        sb.AppendLine();
                        sb.AppendLine("== " + a.AlignmentName + " | nhóm " + a.SampleLineGroupName + " | cọc " + a.Stakes.Count + " | tạo " + a.CreatedCount
                                      + " | lỗi " + a.FailedCount + " | lý trình " + a.StartStation.ToString("0.###") + " – " + a.EndStation.ToString("0.###"));
                        foreach (var n in a.Notes) sb.AppendLine("  - " + n);
                    }
                    if (res.Notes.Count > 0) sb.AppendLine().AppendLine("Ghi chú chung:");
                    foreach (var n in res.Notes) sb.AppendLine("  - " + n);
                }
                if (diagnostics.Count > 0)
                {
                    sb.AppendLine().AppendLine("Lỗi Civil 3D từng cọc (tuyến | cọc | lý trình | cách tạo | tọa độ, hướng | lỗi):");
                    foreach (var d in diagnostics.Take(2000)) sb.AppendLine("  " + d);
                }
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                return path;
            }
            catch (System.Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                return null;
            }
        }

        private static StakeoutInput Clone(StakeoutInput i)
            => YFaster.Core.Json.JsonDto.Deserialize<StakeoutInput>(YFaster.Core.Json.JsonDto.Serialize(i));
    }
}
