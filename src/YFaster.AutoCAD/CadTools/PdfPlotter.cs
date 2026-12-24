using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.PlottingServices;
using YFaster.Core.Cad;
using YFaster.Core.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Exception = System.Exception;

namespace YFaster.AutoCAD.CadTools
{
    /// <summary>Một tờ đã lập kế hoạch in.</summary>
    internal sealed class PlotJob
    {
        public string Key = string.Empty;
        public string Name = string.Empty;
        public string LayoutName = string.Empty;
        public ObjectId LayoutId;
        public bool IsModel;
        public Box2 Window;
        public string Media = string.Empty;
        public bool MediaMatched;
        public bool Rotate;
        public string Note = string.Empty;
        public List<AttributeValue> Attributes = new List<AttributeValue>();

        public PlotSheetInfo ToInfo() => new PlotSheetInfo
        {
            Key = Key,
            Name = Name,
            LayoutName = LayoutName,
            Media = Media,
            MediaMatched = MediaMatched,
            Rotate = Rotate,
            Note = Note,
            Attributes = Attributes,
        };
    }

    /// <summary>
    /// Lập danh sách tờ in và in PDF bằng PlotEngine của AutoCAD (chạy được trong AutoCAD thuần và Civil 3D).
    /// Không sửa thiết lập trang của layout: mỗi tờ dùng một PlotSettings tạm, sao chép từ layout rồi ghi đè.
    /// </summary>
    internal static class PdfPlotter
    {
        // Bộ nhớ đệm trong phiên AutoCAD: hỏi danh sách máy in/khổ giấy có thể phải chờ máy in mạng (Windows),
        // nên chỉ hỏi một lần.
        private static List<string>? _devices;
        private static List<string>? _styleSheets;
        private static readonly Dictionary<string, List<string>> MediaCache = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Danh sách máy in/plotter (.pc3, máy in Windows) mà AutoCAD thấy. Chậm nếu có máy in mạng không kết nối,
        /// nên form chỉ gọi khi người dùng mở danh sách máy in.
        /// </summary>
        public static List<string> Devices()
        {
            if (_devices != null) return _devices;
            try { _devices = ToList(PlotSettingsValidator.Current.GetPlotDeviceList()); }
            catch (Exception) { return new List<string>(); }
            return _devices;
        }

        /// <summary>Danh sách máy in đã hỏi trong phiên này (rỗng nếu chưa hỏi): không chờ máy in mạng.</summary>
        public static List<string> CachedDevices() => _devices ?? new List<string>();

        /// <summary>Danh sách bảng nét in (.ctb/.stb).</summary>
        public static List<string> StyleSheets()
        {
            if (_styleSheets != null) return _styleSheets;
            try { _styleSheets = ToList(PlotSettingsValidator.Current.GetPlotStyleSheetList()); }
            catch (Exception) { return new List<string>(); }
            return _styleSheets;
        }

        /// <summary>
        /// Danh sách khổ giấy (tên chuẩn) của máy in, chỉ hỏi đúng máy in đó (không chạm máy in của layout
        /// hay máy in mặc định của Windows). Máy in không có → ServiceException.
        /// </summary>
        public static List<string> MediaList(string device)
        {
            if (MediaCache.TryGetValue(device ?? string.Empty, out var cached)) return cached;
            List<string>? list = null;
            try
            {
                var pc = PlotConfigManager.SetCurrentConfig(device);
                if (pc != null) list = ToList(pc.CanonicalMediaNames);
            }
            catch (Exception) { list = null; }

            if (list == null || list.Count == 0)
            {
                var psv = PlotSettingsValidator.Current;
                using (var ps = new PlotSettings(true))
                {
                    try
                    {
                        psv.SetPlotConfigurationName(ps, device, null);
                        psv.RefreshLists(ps);
                        list = ToList(psv.GetCanonicalMediaNameList(ps));
                    }
                    catch (Exception ex)
                    {
                        throw new ServiceException("Không dùng được máy in \"" + device + "\": " + ex.Message
                                                   + ". Kiểm tra tên .pc3 trong YT_CAIDAT.", ex);
                    }
                }
            }
            MediaCache[device ?? string.Empty] = list;
            return list;
        }

        /// <summary>Lập danh sách tờ theo tham số (đã điền mặc định từ cài đặt).</summary>
        public static List<PlotJob> Plan(Transaction tr, Database db, PlotPdfInput input, List<string> medias, string defaultMedia)
        {
            return input.Source == PlotSource.Layouts
                ? PlanLayouts(tr, db, input, medias, defaultMedia)
                : PlanModelFrames(tr, db, input, medias, defaultMedia);
        }

        private static List<PlotJob> PlanLayouts(Transaction tr, Database db, PlotPdfInput input, List<string> medias, string defaultMedia)
        {
            var spaces = CadBlockReader.Spaces(tr, db, false, true);
            var byName = spaces.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
            var chosen = new List<DrawingSpace>();
            if (input.Layouts != null && input.Layouts.Count > 0)
            {
                foreach (var n in input.Layouts)
                {
                    if (!byName.TryGetValue(n ?? string.Empty, out var sp))
                        throw new ServiceException("Không có layout \"" + n + "\".");
                    chosen.Add(sp);
                }
            }
            else chosen = spaces;

            var jobs = new List<PlotJob>();
            foreach (var sp in chosen)
            {
                var lo = (Layout)tr.GetObject(sp.LayoutId, OpenMode.ForRead);
                var job = new PlotJob { Key = sp.Name, Name = sp.Name, LayoutName = sp.Name, LayoutId = sp.LayoutId };

                // Giữ khổ của layout nếu máy in PDF có khổ đó; nếu không, khớp theo kích thước giấy của layout.
                string cur = lo.CanonicalMediaName ?? string.Empty;
                var same = medias.FirstOrDefault(m => string.Equals(m, cur, StringComparison.OrdinalIgnoreCase));
                if (same != null)
                {
                    job.Media = same;
                    job.MediaMatched = true;
                }
                else
                {
                    double k = lo.PlotPaperUnits == PlotPaperUnit.Inches ? 25.4 : 1.0;
                    var size = lo.PlotPaperSize;
                    var m = PaperMatcher.Match(size.X * k, size.Y * k, medias);
                    if (m != null)
                    {
                        job.Media = m.Media.CanonicalName;
                        job.MediaMatched = true;
                        job.Rotate = m.Rotate;
                        job.Note = "Khổ của layout (" + cur + ") không có trong máy in PDF, dùng khổ tương đương.";
                    }
                    else
                    {
                        job.Media = defaultMedia;
                        job.Note = "Không khớp khổ giấy của layout, dùng khổ mặc định.";
                    }
                }
                jobs.Add(job);
            }
            return jobs;
        }

        /// <summary>
        /// Mỗi block/XREF khung tên là một tờ, tìm trong Model và mọi layout giấy (một layout có thể "dàn" nhiều khung).
        /// Thứ tự: Model trước rồi theo tab layout; trong mỗi không gian theo hàng/cột.
        /// </summary>
        private static List<PlotJob> PlanModelFrames(Transaction tr, Database db, PlotPdfInput input, List<string> medias, string defaultMedia)
        {
            var spaces = CadBlockReader.Spaces(tr, db, true, true);
            var spaceByBtr = spaces.ToDictionary(s => s.BlockTableRecordId);
            var frames = new List<(BlockReference Br, string Name, DrawingSpace Space)>();
            if (input.FrameHandles != null && input.FrameHandles.Count > 0)
            {
                foreach (var h in input.FrameHandles)
                {
                    var id = Infrastructure.DrawingHelpers.FromHandle(db, h, "khung tên");
                    if (!(tr.GetObject(id, OpenMode.ForRead) is BlockReference br) || !spaceByBtr.TryGetValue(br.OwnerId, out var sp))
                        throw new ServiceException("Handle " + h + " không phải block khung tên trong Model hoặc layout.");
                    frames.Add((br, CadBlockReader.EffectiveDefinition(tr, br).Name, sp));
                }
            }
            else
            {
                if (string.IsNullOrWhiteSpace(input.FrameBlockFilter))
                    throw new ServiceException("Chưa có tên block khung tên. Đặt trong YT_CAIDAT hoặc chọn một khung mẫu.");
                var match = WildcardMatcher.Create(input.FrameBlockFilter);
                foreach (var sp in spaces)
                {
                    var btr = (BlockTableRecord)tr.GetObject(sp.BlockTableRecordId, OpenMode.ForRead);
                    foreach (ObjectId id in btr)
                    {
                        if (id.ObjectClass.DxfName != "INSERT") continue;
                        var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                        BlockTableRecord def;
                        try { def = CadBlockReader.EffectiveDefinition(tr, br); }
                        catch (Autodesk.AutoCAD.Runtime.Exception) { continue; }
                        if (CadBlockReader.IsCountable(def, true) && match(def.Name))
                            frames.Add((br, def.Name, sp));
                    }
                }
            }

            // Ô chữ của khung XREF (mẫu YT_KHUNGTEN_MAU) dùng được trong mẫu tên tệp {TT:TEN_O}
            var cells = new Dictionary<string, Dictionary<string, TextCandidate>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var f in TextFieldReader.Find(tr, db, CadSettings.Load().TextTemplates))
                    cells[f.Frame.Handle.ToString()] = f.Cells;
            }
            catch (Exception) { /* không có mẫu ô chữ: bỏ qua */ }

            var jobs = new List<PlotJob>();
            var jobSpace = new Dictionary<PlotJob, DrawingSpace>();
            foreach (var f in frames)
            {
                var br = f.Br;
                if (!CadBlockReader.TryFrameGeometry(tr, br, out var box, out double w, out double h, out bool skewed)) continue;
                var job = new PlotJob
                {
                    Key = br.Handle.ToString(),
                    LayoutName = f.Space.Name,
                    LayoutId = f.Space.LayoutId,
                    IsModel = true, // in theo cửa sổ = khung
                    Window = box,
                    Attributes = CadBlockReader.ReadAttributes(tr, br),
                };
                if (cells.TryGetValue(job.Key, out var c))
                    foreach (var kv in c)
                        if (!job.Attributes.Any(a => string.Equals(a.Tag, kv.Key, StringComparison.OrdinalIgnoreCase)))
                            job.Attributes.Add(new AttributeValue(kv.Key, kv.Value.Text));
                var m = PaperMatcher.Match(w, h, medias);
                if (m != null)
                {
                    job.Media = m.Media.CanonicalName;
                    job.MediaMatched = true;
                    job.Rotate = m.Rotate;
                }
                else
                {
                    job.Media = defaultMedia;
                    var info = MediaInfo.Parse(defaultMedia);
                    job.Rotate = info != null && Math.Abs(w - h) > 1e-9 && (w >= h) != info.Landscape;
                    job.Note = "Kích thước khung " + Math.Round(w, 2) + " × " + Math.Round(h, 2) + " không khớp khổ nào, in vừa khổ mặc định.";
                }
                if (skewed) job.Note = (job.Note + " Khung xoay lệch, vùng in là khung bao ngoài.").Trim();
                jobs.Add(job);
                jobSpace[job] = f.Space;
            }

            if (input.FrameHandles == null || input.FrameHandles.Count == 0)
            {
                var ordered = new List<PlotJob>();
                foreach (var g in jobs.GroupBy(j => jobSpace[j].TabOrder).OrderBy(g => g.Key))
                {
                    var items = g.ToList();
                    ordered.AddRange(SheetSorter.Sort(items.Select(j => j.Window).ToList(), input.Order).Select(i => items[i]));
                }
                jobs = ordered;
            }
            var names = frames.ToDictionary(f => f.Br.Handle.ToString(), f => f.Name, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < jobs.Count; i++)
            {
                string where = jobs[i].LayoutName == CadBlockReader.ModelName ? "Model" : jobs[i].LayoutName;
                jobs[i].Name = where + " #" + (i + 1) + " (" + names[jobs[i].Key] + ")";
            }
            return jobs;
        }

        /// <summary>
        /// In các tờ. Gộp = 1 tệp nhiều trang (<paramref name="files"/> có 1 phần tử), không gộp = mỗi tờ 1 tệp.
        /// Mỗi tệp PDF là một lần BeginPlot…EndPlot riêng (đúng mẫu của Autodesk: một document cho mỗi lần plot).
        /// Ghi ra tệp tạm, in xong trọn vẹn mới thay tệp đích (in lỗi không làm mất bản PDF cũ).
        /// Tạm đặt BACKGROUNDPLOT = 0, đổi layout hiện hành khi cần rồi trả lại như cũ.
        /// </summary>
        public static PlotPdfResult Plot(Database db, string documentName, List<PlotJob> jobs, IList<string> files,
                                         bool combine, string device, string styleSheet, ServiceContext context)
        {
            var result = new PlotPdfResult();
            if (jobs.Count == 0) return result;
            if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting)
                throw new ServiceException("AutoCAD đang in một lệnh khác. Đợi in xong rồi chạy lại.");

            // Nhóm tờ theo tệp đích
            var groups = new List<KeyValuePair<string, List<PlotJob>>>();
            if (combine) groups.Add(new KeyValuePair<string, List<PlotJob>>(files[0], jobs));
            else for (int i = 0; i < jobs.Count; i++) groups.Add(new KeyValuePair<string, List<PlotJob>>(files[i], new List<PlotJob> { jobs[i] }));

            object oldBg = AcApp.GetSystemVariable("BACKGROUNDPLOT");
            var lm = LayoutManager.Current;
            string oldLayout = lm.CurrentLayout;
            bool styleWarned = false, cancelled = false;
            int done = 0;
            try
            {
                AcApp.SetSystemVariable("BACKGROUNDPLOT", (short)0);
                foreach (var g in groups)
                {
                    if (cancelled)
                    {
                        foreach (var j in g.Value) Fail(result, j, "Đã hủy.");
                        continue;
                    }
                    string error = PlotOneFile(db, documentName, g.Key, g.Value, device, styleSheet, ref styleWarned, ref cancelled,
                                               done, jobs.Count, lm, context);
                    if (error == null)
                    {
                        foreach (var j in g.Value)
                        {
                            result.Sheets.Add(new PlotSheetResult { Name = j.Name, Media = j.Media, MediaMatched = j.MediaMatched, File = g.Key, Success = true });
                            result.Plotted++;
                        }
                        result.Files.Add(g.Key);
                    }
                    else
                    {
                        foreach (var j in g.Value) Fail(result, j, error);
                    }
                    done += g.Value.Count;
                }
            }
            finally
            {
                try
                {
                    if (!string.Equals(lm.CurrentLayout, oldLayout, StringComparison.OrdinalIgnoreCase)) lm.CurrentLayout = oldLayout;
                }
                catch (Exception) { /* không trả được layout cũ: người dùng tự chuyển tab */ }
                AcApp.SetSystemVariable("BACKGROUNDPLOT", oldBg);
            }
            return result;
        }

        private static void Fail(PlotPdfResult result, PlotJob j, string message)
        {
            result.Sheets.Add(new PlotSheetResult { Name = j.Name, Media = j.Media, MediaMatched = j.MediaMatched, Message = message });
            result.Failed++;
        }

        /// <summary>In một tệp PDF (1 hoặc nhiều trang). Trả null nếu đạt, ngược lại là thông điệp lỗi.</summary>
        private static string? PlotOneFile(Database db, string documentName, string file, List<PlotJob> pages, string device,
                                           string styleSheet, ref bool styleWarned, ref bool cancelled, int doneBefore, int total,
                                           LayoutManager lm, ServiceContext context)
        {
            string temp = TempPath(file);
            var keep = new List<PlotSettings>(); // giữ sống tới EndPlot vì PlotInfo của document tham chiếu tới
            bool docOpen = false, plotOpen = false;
            string? error = null;
            try
            {
                DeleteQuietly(temp);
                using (var engine = PlotFactory.CreatePublishEngine())
                using (var dlg = new PlotProgressDialog(false, pages.Count, true))
                {
                    dlg.set_PlotMsgString(PlotMessageIndex.DialogTitle, "YFaster — In PDF hàng loạt");
                    dlg.set_PlotMsgString(PlotMessageIndex.CancelJobButtonMessage, "Hủy toàn bộ");
                    dlg.set_PlotMsgString(PlotMessageIndex.CancelSheetButtonMessage, "Hủy tờ này");
                    dlg.set_PlotMsgString(PlotMessageIndex.SheetSetProgressCaption, "Tiến độ");
                    dlg.set_PlotMsgString(PlotMessageIndex.SheetProgressCaption, "Tờ đang in");
                    dlg.LowerPlotProgressRange = 0;
                    dlg.UpperPlotProgressRange = 100;
                    dlg.PlotProgressPos = 0;
                    dlg.OnBeginPlot();
                    dlg.IsVisible = true;
                    engine.BeginPlot(dlg, null);
                    plotOpen = true;

                    try
                    {
                        for (int i = 0; i < pages.Count; i++)
                        {
                            if (dlg.IsPlotCancelled) { cancelled = true; error = "Đã hủy."; break; }
                            var job = pages[i];
                            if (!string.Equals(lm.CurrentLayout, job.LayoutName, StringComparison.OrdinalIgnoreCase))
                            {
                                lm.CurrentLayout = job.LayoutName;
                                // Tái tạo hình để viewport áp lại layer đóng băng riêng (VP Freeze) trước khi in
                                try { AcApp.DocumentManager.MdiActiveDocument?.Editor.Regen(); }
                                catch (Exception) { /* bỏ qua */ }
                            }

                            var ps = BuildSettings(db, job, device, styleSheet, ref styleWarned, context);
                            keep.Add(ps);
                            var pi = new PlotInfo { Layout = job.LayoutId, OverrideSettings = ps };
                            var piv = new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled };
                            piv.Validate(pi);

                            if (i == 0)
                            {
                                engine.BeginDocument(pi, documentName, null, 1, true, temp);
                                docOpen = true;
                            }
                            dlg.set_PlotMsgString(PlotMessageIndex.Status,
                                "Đang in " + job.Name + " (" + (doneBefore + i + 1) + "/" + total + ")");
                            dlg.OnBeginSheet();
                            dlg.LowerSheetProgressRange = 0;
                            dlg.UpperSheetProgressRange = 100;
                            dlg.SheetProgressPos = 0;
                            using (var ppi = new PlotPageInfo())
                                engine.BeginPage(ppi, pi, i == pages.Count - 1, null);
                            engine.BeginGenerateGraphics(null);
                            dlg.SheetProgressPos = 50;
                            engine.EndGenerateGraphics(null);
                            engine.EndPage(null);
                            dlg.SheetProgressPos = 100;
                            dlg.OnEndSheet();
                            dlg.PlotProgressPos = (int)(100.0 * (i + 1) / pages.Count);
                        }
                    }
                    catch (Exception ex)
                    {
                        error = ex.Message;
                    }
                    finally
                    {
                        if (docOpen)
                        {
                            try { engine.EndDocument(null); }
                            catch (Exception ex) { error ??= "Không đóng được tệp PDF: " + ex.Message; }
                        }
                        try
                        {
                            dlg.PlotProgressPos = 100;
                            dlg.OnEndPlot();
                            if (plotOpen) engine.EndPlot(null);
                        }
                        catch (Exception ex) { error ??= "Lỗi kết thúc in: " + ex.Message; }
                    }
                }
            }
            catch (Exception ex)
            {
                error ??= ex.Message;
            }
            finally
            {
                foreach (var ps in keep) ps.Dispose();
            }

            if (error != null || !File.Exists(temp))
            {
                DeleteQuietly(temp);
                return error ?? "Máy in không tạo ra tệp PDF.";
            }
            try
            {
                if (File.Exists(file)) File.Delete(file);
                File.Move(temp, file);
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return "Đã in ra " + temp + " nhưng không thay được " + file + " (tệp đang mở?): " + ex.Message;
            }
        }

        /// <summary>Tệp tạm cạnh tệp đích (cùng ổ đĩa để đổi tên nhanh).</summary>
        private static string TempPath(string file)
        {
            var dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir ?? string.Empty, "~yt_" + Path.GetFileNameWithoutExtension(file) + ".pdf");
        }

        private static void DeleteQuietly(string file)
        {
            try { if (File.Exists(file)) File.Delete(file); }
            catch (Exception) { /* bỏ qua */ }
        }

        private static PlotSettings BuildSettings(Database db, PlotJob job, string device, string styleSheet, ref bool styleWarned,
                                                  ServiceContext context)
        {
            PlotSettings ps;
            // Chỉ đọc layout trong một giao dịch ngắn: khi in không giữ giao dịch nào mở (xem PlotPdfService.PlotInteractive)
            using (var t = db.TransactionManager.StartOpenCloseTransaction())
            {
                var lo = (Layout)t.GetObject(job.LayoutId, OpenMode.ForRead);
                ps = new PlotSettings(lo.ModelType);
                ps.CopyFrom(lo);
                t.Commit();
            }
            var psv = PlotSettingsValidator.Current;
            // Đổi sang máy in PDF TRƯỚC khi RefreshLists: RefreshLists trên máy in của layout (thường là máy in
            // mạng) làm AutoCAD hiện "Waiting for printer connection" cho từng tờ.
            psv.SetPlotConfigurationName(ps, device, job.Media);
            psv.RefreshLists(ps);

            if (job.IsModel)
            {
                var w = job.Window;
                psv.SetPlotWindowArea(ps, new Extents2d(w.MinX, w.MinY, w.MaxX, w.MaxY));
                psv.SetPlotType(ps, Autodesk.AutoCAD.DatabaseServices.PlotType.Window);
                psv.SetUseStandardScale(ps, true);
                psv.SetStdScaleType(ps, StdScaleType.ScaleToFit);
                psv.SetPlotCentered(ps, true);
                psv.SetPlotRotation(ps, job.Rotate ? PlotRotation.Degrees090 : PlotRotation.Degrees000);
            }
            else if (job.Rotate)
            {
                psv.SetPlotRotation(ps, Rotate90(ps.PlotRotation));
            }

            if (!string.IsNullOrWhiteSpace(styleSheet))
            {
                try { psv.SetCurrentStyleSheet(ps, styleSheet); }
                catch (Exception)
                {
                    if (!styleWarned) context.Warn("Không tìm thấy bảng nét in \"" + styleSheet + "\", giữ bảng nét của layout.");
                    styleWarned = true;
                }
            }
            return ps;
        }

        private static PlotRotation Rotate90(PlotRotation r)
        {
            switch (r)
            {
                case PlotRotation.Degrees000: return PlotRotation.Degrees090;
                case PlotRotation.Degrees090: return PlotRotation.Degrees180;
                case PlotRotation.Degrees180: return PlotRotation.Degrees270;
                default: return PlotRotation.Degrees000;
            }
        }

        private static List<string> ToList(StringCollection? sc)
        {
            var list = new List<string>();
            if (sc == null) return list;
            foreach (var s in sc) if (!string.IsNullOrEmpty(s)) list.Add(s!);
            return list;
        }
    }
}
