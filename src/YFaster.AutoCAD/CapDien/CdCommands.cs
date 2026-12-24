using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Core;
using YFaster.Core.CapDien;
using YFaster.Core.Services;
using YFaster.UI.Forms;
using YFaster.UI.Forms.CapDien;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.AutoCAD.CapDien.CdCommands))]

namespace YFaster.AutoCAD.CapDien
{
    /// <summary>Lệnh giao diện Cấp điện chạy được trên cả AutoCAD và Civil 3D: chiều dài cáp, gán loại cáp, thống kê thiết bị.</summary>
    public sealed class CdCommands
    {
        private static readonly CultureInfo Cu = CultureInfo.CurrentCulture;

        // Tham số lần chạy trước trong phiên
        private static CableInput? _lastCable;
        private static DeviceScheduleInput? _lastSchedule;
        private static Form? _cableForm, _cableResult, _scheduleForm, _scheduleResult, _deviceForm;

        [CommandMethod("YT_CD_CAP")]
        [RibbonCommand(Discipline.CapDien, "Chiều dài\ncáp", Glyph = "≈", Order = 20,
            TooltipTitle = "Chiều dài cáp có dự phòng",
            Tooltip = "Tính chiều dài cáp theo loại và tiết diện từ polyline, cộng dự phòng và chiều dài lên, xuống cột, tủ. Báo đầu hở, đường chồng, đường chưa gán loại.",
            Description = "Chiều dài cáp Lc = m[L(1 + k/100) + tổng n·a] với m số sợi, L chiều dài đường vẽ, k = AllowancePercent, a = DropAtPole hoặc DropAtCabinet, "
                + "n = 1 ở đầu cáp, n = 2 ở cột trung gian. Loại cáp lấy theo từng đường (YT_CD_GANCAP) hoặc theo layer (Layers). Cột, tủ nhận theo bảng khai báo thiết bị "
                + "và cột do YT_CD_COT rải. Đầu cáp xa hơn Tolerance thì báo hở và không cộng a. Đường chồng khít, chưa gán loại liệt kê riêng ở Excluded. "
                + "Hào chỉ lấy từ TrenchLayers. k hoặc a bằng 0 thì có cảnh báo trong Warnings. Ghi .xlsx nếu có ExcelPath. Chỉ đọc bản vẽ.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(CableLengthService))]
        public void ChieuDaiCap() => OpenCable();

        [CommandMethod("YT_CD_GANCAP")]
        [RibbonCommand(Discipline.CapDien, "Gán loại cáp", Glyph = "✎", Order = 25, Large = false,
            TooltipTitle = "Gán loại cáp cho từng đường",
            Tooltip = "Mở hộp thoại Chiều dài cáp để gán loại cáp, tiết diện, số sợi, ống luồn cho các đường chọn trên bản vẽ.",
            Description = "Ghi loại cáp (Spec: loại, tiết diện, số sợi, ống luồn) vào từng đường trong Handles; Clear = true thì xóa. "
                + "Loại gán riêng được ưu tiên hơn loại theo layer khi chạy YT_CD_CAP. Đối tượng không phải đường hoặc nằm trên layer khóa bị bỏ và báo số lượng.",
            Access = CommandAccess.Write,
            Service = typeof(CableAssignService))]
        public void GanLoaiCap() => OpenCable();

        [CommandMethod("YT_CD_THONGKE")]
        [RibbonCommand(Discipline.CapDien, "Thống kê\nthiết bị", Glyph = "Σ", Order = 30,
            TooltipTitle = "Thống kê cột, đèn, tủ, móng, tiếp địa",
            Tooltip = "Đổi block thành vật tư theo bảng khai báo: cột kéo theo đèn, móng, tiếp địa; tổng công suất đặt; kèm bảng cáp. Block lạ vào nhóm Chưa khai báo.",
            Description = "Thống kê block trong Model Space (hoặc Handles) theo bảng khai báo thiết bị đã lưu và Devices: danh sách cột, đèn, tủ kèm tên, tuyến, lý trình, "
                + "X (Bắc), Y (Đông); số lượng theo loại, móng, tiếp địa; tổng công suất đặt (kW). Block chưa khai báo trả ở Undeclared. "
                + "IncludeCables = true thì tính thêm cáp theo Cable. Ghi .xlsx nếu có ExcelPath. Chỉ đọc bản vẽ.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(DeviceScheduleService))]
        public void ThongKe()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null || CdHost.Reuse(_scheduleForm, doc)) return;
            var ed = doc.Editor;
            HostInfo.ApplyThemeToUi();
            var form = new CdScheduleForm(_lastSchedule ?? new DeviceScheduleInput(), CdRoutes.Factory != null);
            var host = new CdHost(doc, form);
            form.PickRequested += () => host.InCommandContext(() => Pick(ed, "INSERT", "Chọn các block cần thống kê: "), form.SetPicked);
            form.DevicesRequested += () => { if (host.EnsureActive()) OpenDevices(); };
            form.CableRequested += () => { if (host.EnsureActive()) OpenCable(); };
            form.RunRequested += input =>
            {
                if (!host.EnsureActive()) { form.SetStatus("Chuyển về bản vẽ " + host.Name + " rồi bấm lại."); return; }
                _lastSchedule = new DeviceScheduleInput { MaxRouteDistance = input.MaxRouteDistance, IncludeCables = input.IncludeCables };
                if (input.IncludeCables)
                {
                    // Hộp thoại cáp đang mở thì lấy số đang nhập ở đó, kể cả khi chưa bấm Tính
                    var open = _cableForm is CdCableForm c && !c.IsDisposed && c.Tag is CdHost h && h.Document == doc ? c : null;
                    var cable = open == null ? CurrentCable() : open.ReadInput();
                    if (cable == null) { form.SetStatus("Số liệu ở hộp thoại Chiều dài cáp chưa hợp lệ, sửa rồi thống kê lại."); return; }
                    cable.Handles.Clear();
                    input.Cable = cable;
                    if (!ConfirmAllowance(ed, doc, form, input.Cable))
                    {
                        OpenCable();
                        (_cableForm as CdCableForm)?.FocusAllowance();
                        form.SetStatus("Nhập dự phòng ở hộp thoại Chiều dài cáp, bấm Tính, rồi thống kê lại.");
                        return;
                    }
                }
                var res = CdHost.RunSafe(ed, "YT_CD_THONGKE", () => ServiceRunner.Run(new DeviceScheduleService(), input));
                if (res == null) { form.SetStatus("Không chạy được, xem thông báo trên dòng lệnh."); return; }
                ShowSchedule(doc, res);
                form.SetStatus(res.Devices.Count + " thiết bị, " + res.TotalPowerKw.ToString("0.###", Cu) + " kW."
                               + (res.Undeclared.Count > 0 ? " Còn " + res.Undeclared.Count + " tên block chưa khai báo." : string.Empty));
            };
            CdHost.Track(ref _scheduleForm, form);
        }

        // ---------- cáp ----------

        /// <summary>Tham số cáp đang dùng: lần chạy gần nhất trong phiên, hoặc khai báo đã lưu trên máy (k, a bằng 0).</summary>
        private static CableInput CurrentCable()
        {
            var s = CdStore.Cable();
            return new CableInput
            {
                Layers = s.Layers, TrenchLayers = s.TrenchLayers, Tolerance = s.Tolerance,
                AllowancePercent = _lastCable?.AllowancePercent ?? 0, DropAtPole = _lastCable?.DropAtPole ?? 0, DropAtCabinet = _lastCable?.DropAtCabinet ?? 0,
            };
        }

        private static void OpenCable()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null || CdHost.Reuse(_cableForm, doc)) return;
            var ed = doc.Editor;
            var layers = CdHost.RunSafe(ed, "YT_CD_CAP", () => ReadOnly(doc, LayerNames));
            if (layers == null) return;
            HostInfo.ApplyThemeToUi();
            var form = new CdCableForm(layers, CurrentCable());
            var host = new CdHost(doc, form);
            form.DevicesRequested += () => { if (host.EnsureActive()) OpenDevices(); };
            form.PickRequested += () => host.InCommandContext(() => Pick(ed, CdReader.CurveFilter, "Chọn các đường cáp (và hào) cần tính: "), form.SetPicked);
            form.AssignRequested += input => host.InCommandContext(() =>
            {
                var hs = Pick(ed, CdReader.CurveFilter, input.Clear ? "Chọn các đường cần xóa loại cáp gán riêng: " : "Chọn các đường cần gán loại cáp: ");
                if (hs == null) return null;
                input.Handles = hs;
                return CdHost.RunSafe(ed, "YT_CD_GANCAP", () => ServiceRunner.Run(new CableAssignService(), input));
            }, r => form.SetStatus(r == null ? "Chưa gán đường nào."
                : (input.Clear ? "Đã xóa loại gán riêng của " : "Đã gán ") + r.Count + " đường" + (r.Skipped > 0 ? ", bỏ " + r.Skipped + " đối tượng (layer khóa hoặc không phải đường)" : string.Empty)
                  + ". U để hoàn tác."));
            form.RunRequested += input =>
            {
                if (!host.EnsureActive()) { form.SetStatus("Chuyển về bản vẽ " + host.Name + " rồi bấm lại."); return; }
                if (!CdStore.SaveCable(new CableSettings { Layers = input.Layers, TrenchLayers = input.TrenchLayers, Tolerance = input.Tolerance }))
                    ed.WriteMessage("\n[YFaster] Không lưu được loại cáp theo layer vào " + CdStore.CablePath + " (tệp hỏng hoặc đang bị khóa); lần chạy này vẫn dùng.");
                if (!ConfirmAllowance(ed, doc, form, input)) { form.FocusAllowance(); return; }
                _lastCable = input;
                var res = CdHost.RunSafe(ed, "YT_CD_CAP", () => ServiceRunner.Run(new CableLengthService(), input));
                if (res == null) { form.SetStatus("Không chạy được, xem thông báo trên dòng lệnh."); return; }
                ShowCable(doc, res);
                form.SetStatus(res.Cables.Count + " đường cáp, tổng " + res.TotalLength.ToString("N1", Cu) + " m."
                               + (res.Excluded.Count > 0 ? " " + res.Excluded.Count + " đường không cộng." : string.Empty)
                               + (res.OpenEnds > 0 ? " " + res.OpenEnds + " đầu hở." : string.Empty));
            };
            CdHost.Track(ref _cableForm, form);
        }

        /// <summary>Dự phòng còn bằng 0 thì hỏi. False = người dùng chọn nhập dự phòng.</summary>
        private static bool ConfirmAllowance(Editor ed, Document doc, Form owner, CableInput input)
        {
            var nodes = CdHost.RunSafe(ed, "YT_CD_CAP", () => ReadOnly(doc, ctx => CdReader.Nodes(ctx, DeviceCatalog.Index(CdStore.Devices()))));
            if (nodes == null) return true; // lỗi đọc bản vẽ sẽ báo lại khi tính
            var zero = CableCalculator.ZeroAllowances(input, nodes.Any(n => n.Kind == CdKind.Cot), nodes.Any(n => n.Kind == CdKind.Tu));
            return zero.Count == 0 || CdFormBase.ConfirmZeroAllowance(owner, zero);
        }

        private static List<IReadOnlyList<string>> TextRows(IEnumerable<object?[]> rows)
            => rows.Select(r => (IReadOnlyList<string>)r.Select(c => c is double v ? v.ToString("#,##0.###", Cu) : Convert.ToString(c, Cu) ?? string.Empty).ToList()).ToList();

        private static List<IReadOnlyList<string>> CableRows(CableResult res)
            => res.Cables.Select(c => (IReadOnlyList<string>)new[]
            {
                c.Spec.CableType, c.Spec.Section, c.Spec.Strands.ToString(Cu), c.Spec.Conduit, c.StartNode, c.EndNode, c.PassCount.ToString(Cu),
                c.Length.ToString("N2", Cu), c.Drop.ToString("N2", Cu), c.Total.ToString("N2", Cu), c.Layer, c.Note,
            }).ToList();

        private static void ShowCable(Document doc, CableResult res)
        {
            string footer = "Tổng " + res.TotalLength.ToString("N1", Cu) + " m cáp"
                            + (res.TotalTrench > 0 ? " · Hào " + res.TotalTrench.ToString("N1", Cu) + " m" : string.Empty)
                            + (res.Warnings.Count > 0 ? " · " + string.Join(" ", res.Warnings) : string.Empty);
            var form = new TableResultForm("Chiều dài cáp", CableCalculator.FormulaNote(res) + " Nhấp đúp để phóng tới đường cáp.", CableCalculator.Headers, CableRows(res), footer)
            {
                ExcelWorkbookFactory = () => CableCalculator.ToWorkbook(res),
                ExportWithProgress = true,
            };
            form.Grid.FitColumn(0);
            var rh = new CdHost(doc, form);
            form.Grid.RowActivated += i => { if (i >= 0 && i < res.Cables.Count) rh.ZoomTo(res.Cables[i].MidX, res.Cables[i].MidY); };
            form.AddTab("Cáp", "Tổng hợp", CableCalculator.SummaryHeaders,
                TextRows(CableCalculator.SummaryRows(res)).Concat(res.Warnings.Concat(res.Notes).Select(n => (IReadOnlyList<string>)new[] { "Ghi chú: " + n })).ToList()).FitColumn(0);
            if (res.Excluded.Count > 0)
            {
                var ex = form.AddTab("Cáp", "Không cộng (" + res.Excluded.Count + ")", CableCalculator.ExcludedHeaders,
                    res.Excluded.Select(x => (IReadOnlyList<string>)new[] { x.Reason, x.Layer, x.Length.ToString("N2", Cu), x.Handle }).ToList());
                ex.FitColumn(0);
                ex.RowActivated += i => { if (i >= 0 && i < res.Excluded.Count) rh.ZoomTo(res.Excluded[i].MidX, res.Excluded[i].MidY); };
            }
            CdHost.ShowResult(ref _cableResult, form);
        }

        // ---------- thống kê ----------

        private static void ShowSchedule(Document doc, DeviceScheduleResult res)
        {
            string footer = string.Join("; ", res.Summary.Where(s => s.Group == "Cột" || s.Group == "Tủ").Select(s => s.TypeName + ": " + s.Count))
                            + " · Công suất đặt " + res.TotalPowerKw.ToString("0.###", Cu) + " kW"
                            + (res.Undeclared.Count > 0 ? " · " + res.Undeclared.Sum(u => u.Count) + " block chưa khai báo" : string.Empty);
            var rows = res.Devices.Select(d => (IReadOnlyList<string>)new[]
            {
                DeviceCatalog.KindText(d.Kind), d.Name, d.TypeName, d.AlignmentName, d.Station.HasValue ? StationFormatter.Format(d.Station.Value) : string.Empty,
                d.Northing.ToString("N3", Cu), d.Easting.ToString("N3", Cu), d.Lamps > 0 ? d.Lamps.ToString(Cu) : string.Empty,
                d.PowerKw > 0 ? d.PowerKw.ToString("0.###", Cu) : string.Empty, d.Note,
            }).ToList();
            var form = new TableResultForm("Thống kê thiết bị điện", "Nhấp đúp để phóng tới thiết bị; \"Xuất Excel...\" ghi đủ các bảng.", DeviceSchedule.Headers, rows, footer)
            {
                ExcelWorkbookFactory = () => DeviceSchedule.ToWorkbook(res),
                ExportWithProgress = true,
            };
            form.Grid.FitColumn(1);
            var rh = new CdHost(doc, form);
            form.Grid.RowActivated += i => { if (i >= 0 && i < res.Devices.Count) rh.ZoomTo(res.Devices[i].Easting, res.Devices[i].Northing); };
            form.AddTab("Thiết bị", "Tổng hợp", DeviceSchedule.SummaryHeaders,
                TextRows(DeviceSchedule.SummaryRows(res)).Concat(res.Notes.Select(n => (IReadOnlyList<string>)new[] { "Ghi chú: " + n })).ToList()).FitColumn(0);
            if (res.Cables != null)
            {
                form.AddTab("Thiết bị", "Cáp", CableCalculator.Headers, CableRows(res.Cables)).FitColumn(0);
                form.AddTab("Thiết bị", "Tổng hợp cáp", CableCalculator.SummaryHeaders, TextRows(CableCalculator.SummaryRows(res.Cables))).FitColumn(0);
            }
            CdHost.ShowResult(ref _scheduleResult, form);
        }

        // ---------- dùng chung ----------

        /// <summary>Mở bảng khai báo thiết bị cho bản vẽ hiện hành (gọi từ hộp thoại của cả ba lệnh).</summary>
        public static void OpenDevices()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null || CdHost.Reuse(_deviceForm, doc)) return;
            var ed = doc.Editor;
            var blocks = CdHost.RunSafe(ed, "Khai báo thiết bị", () => ReadOnly(doc, CdReader.BlockCounts));
            if (blocks == null) return;
            HostInfo.ApplyThemeToUi();
            var form = new CdDeviceForm(blocks, CdStore.Devices());
            _ = new CdHost(doc, form);
            form.SaveRequested += list =>
            {
                if (CdStore.SaveDevices(list)) return true;
                ed.WriteMessage("\n[YFaster] Không lưu được khai báo thiết bị vào " + CdStore.DevicePath + " (tệp hỏng hoặc đang bị khóa). Tệp cũ được giữ nguyên.");
                return false;
            };
            CdHost.Track(ref _deviceForm, form);
        }

        /// <summary>Đọc bản vẽ trong một giao dịch rồi hủy.</summary>
        public static T ReadOnly<T>(Document doc, Func<AcadServiceContext, T> read)
        {
            using (doc.LockDocument())
            using (var tr = doc.TransactionManager.StartTransaction())
            {
                var r = read(new AcadServiceContext(doc, tr, true));
                tr.Abort();
                return r;
            }
        }

        private static List<string> LayerNames(AcadServiceContext ctx)
        {
            var list = new List<string>();
            foreach (ObjectId id in (LayerTable)ctx.Transaction.GetObject(ctx.Database.LayerTableId, OpenMode.ForRead))
            {
                var l = (LayerTableRecord)ctx.Transaction.GetObject(id, OpenMode.ForRead);
                if (!l.IsDependent) list.Add(l.Name);
            }
            return list;
        }

        /// <summary>Chọn đối tượng trên bản vẽ (chạy trong ngữ cảnh lệnh); hủy hoặc không chọn → null.</summary>
        private static List<string>? Pick(Editor ed, string types, string prompt)
        {
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, types) });
            var r = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\n" + prompt }, filter);
            return r.Status != PromptStatus.OK ? null : r.Value.GetObjectIds().Select(id => id.Handle.ToString()).ToList();
        }
    }
}
