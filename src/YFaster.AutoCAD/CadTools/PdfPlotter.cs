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
        /// <summary>Danh sách máy in/plotter (.pc3, máy in Windows) mà AutoCAD thấy.</summary>
        public static List<string> Devices()
        {
            try { return ToList(PlotSettingsValidator.Current.GetPlotDeviceList()); }
            catch (Exception) { return new List<string>(); }
        }

        /// <summary>Danh sách bảng nét in (.ctb/.stb).</summary>
        public static List<string> StyleSheets()
        {
            try { return ToList(PlotSettingsValidator.Current.GetPlotStyleSheetList()); }
            catch (Exception) { return new List<string>(); }
        }

        /// <summary>Danh sách khổ giấy (tên chuẩn) của máy in. Máy in không có → ServiceException.</summary>
        public static List<string> MediaList(string device)
        {
            var psv = PlotSettingsValidator.Current;
            using (var ps = new PlotSettings(true))
            {
                try
                {
                    psv.SetPlotConfigurationName(ps, device, null);
                    psv.RefreshLists(ps);
                    return ToList(psv.GetCanonicalMediaNameList(ps));
                }
                catch (Exception ex)
                {
                    throw new ServiceException("Không dùng được máy in \"" + device + "\": " + ex.Message
                                               + ". Kiểm tra tên .pc3 trong YT_CAIDAT.", ex);
                }
            }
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

        private static List<PlotJob> PlanModelFrames(Transaction tr, Database db, PlotPdfInput input, List<string> medias, string defaultMedia)
        {
            var model = CadBlockReader.Spaces(tr, db, true, false).First();
            var frames = new List<KeyValuePair<BlockReference, string>>();
            if (input.FrameHandles != null && input.FrameHandles.Count > 0)
            {
                foreach (var h in input.FrameHandles)
                {
                    var id = Infrastructure.DrawingHelpers.FromHandle(db, h, "khung tên");
                    if (!(tr.GetObject(id, OpenMode.ForRead) is BlockReference br) || br.OwnerId != model.BlockTableRecordId)
                        throw new ServiceException("Handle " + h + " không phải block khung tên trong Model.");
                    frames.Add(new KeyValuePair<BlockReference, string>(br, CadBlockReader.EffectiveDefinition(tr, br).Name));
                }
            }
            else
            {
                if (string.IsNullOrWhiteSpace(input.FrameBlockFilter))
                    throw new ServiceException("Chưa có tên block khung tên. Đặt trong YT_CAIDAT hoặc chọn một khung mẫu.");
                var match = WildcardMatcher.Create(input.FrameBlockFilter);
                var ms = (BlockTableRecord)tr.GetObject(model.BlockTableRecordId, OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (id.ObjectClass.DxfName != "INSERT") continue;
                    var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    BlockTableRecord def;
                    try { def = CadBlockReader.EffectiveDefinition(tr, br); }
                    catch (Autodesk.AutoCAD.Runtime.Exception) { continue; }
                    if (CadBlockReader.IsCountable(def, false) && match(def.Name))
                        frames.Add(new KeyValuePair<BlockReference, string>(br, def.Name));
                }
            }

            var jobs = new List<PlotJob>();
            foreach (var f in frames)
            {
                var br = f.Key;
                if (!CadBlockReader.TryFrameGeometry(tr, br, out var box, out double w, out double h, out bool skewed)) continue;
                var job = new PlotJob
                {
                    Key = br.Handle.ToString(),
                    LayoutName = CadBlockReader.ModelName,
                    LayoutId = model.LayoutId,
                    IsModel = true,
                    Window = box,
                    Attributes = CadBlockReader.ReadAttributes(tr, br),
                };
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
            }

            if (input.FrameHandles == null || input.FrameHandles.Count == 0)
            {
                var order = SheetSorter.Sort(jobs.Select(j => j.Window).ToList(), input.Order);
                jobs = order.Select(i => jobs[i]).ToList();
            }
            for (int i = 0; i < jobs.Count; i++)
            {
                var name = frames.First(f => f.Key.Handle.ToString() == jobs[i].Key).Value;
                jobs[i].Name = "Model #" + (i + 1) + " (" + name + ")";
            }
            return jobs;
        }

        /// <summary>
        /// In các tờ. Gộp = 1 tệp nhiều trang (<paramref name="files"/> có 1 phần tử), không gộp = mỗi tờ 1 tệp.
        /// Tạm đặt BACKGROUNDPLOT = 0, đổi layout hiện hành khi cần rồi trả lại như cũ.
        /// </summary>
        public static PlotPdfResult Plot(Transaction tr, Database db, string documentName, List<PlotJob> jobs, IList<string> files,
                                         bool combine, string device, string styleSheet, ServiceContext context)
        {
            var result = new PlotPdfResult();
            if (jobs.Count == 0) return result;
            if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting)
                throw new ServiceException("AutoCAD đang in một lệnh khác. Đợi in xong rồi chạy lại.");

            object oldBg = AcApp.GetSystemVariable("BACKGROUNDPLOT");
            var lm = LayoutManager.Current;
            string oldLayout = lm.CurrentLayout;
            bool styleWarned = false;
            try
            {
                AcApp.SetSystemVariable("BACKGROUNDPLOT", (short)0);
                using (var engine = PlotFactory.CreatePublishEngine())
                using (var dlg = new PlotProgressDialog(false, jobs.Count, true))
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

                    bool docOpen = false;
                    for (int i = 0; i < jobs.Count; i++)
                    {
                        var job = jobs[i];
                        var sheet = new PlotSheetResult { Name = job.Name, Media = job.Media, MediaMatched = job.MediaMatched };
                        result.Sheets.Add(sheet);
                        if (dlg.IsPlotCancelled)
                        {
                            sheet.Message = "Đã hủy.";
                            result.Failed++;
                            continue;
                        }
                        try
                        {
                            if (!string.Equals(lm.CurrentLayout, job.LayoutName, StringComparison.OrdinalIgnoreCase))
                                lm.CurrentLayout = job.LayoutName;

                            using (var ps = BuildSettings(tr, job, device, styleSheet, ref styleWarned, context))
                            {
                                var pi = new PlotInfo { Layout = job.LayoutId, OverrideSettings = ps };
                                var piv = new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled };
                                piv.Validate(pi);

                                bool first = combine ? i == 0 : true;
                                bool last = combine ? i == jobs.Count - 1 : true;
                                string file = combine ? files[0] : files[i];
                                if (first)
                                {
                                    PrepareFile(file);
                                    engine.BeginDocument(pi, documentName, null, 1, true, file);
                                    docOpen = true;
                                }

                                dlg.set_PlotMsgString(PlotMessageIndex.Status, "Đang in " + job.Name + " (" + (i + 1) + "/" + jobs.Count + ")");
                                dlg.OnBeginSheet();
                                dlg.LowerSheetProgressRange = 0;
                                dlg.UpperSheetProgressRange = 100;
                                dlg.SheetProgressPos = 0;

                                using (var ppi = new PlotPageInfo())
                                    engine.BeginPage(ppi, pi, last, null);
                                engine.BeginGenerateGraphics(null);
                                dlg.SheetProgressPos = 50;
                                engine.EndGenerateGraphics(null);
                                engine.EndPage(null);
                                dlg.SheetProgressPos = 100;
                                dlg.OnEndSheet();

                                if (last)
                                {
                                    engine.EndDocument(null);
                                    docOpen = false;
                                    if (!result.Files.Contains(file)) result.Files.Add(file);
                                }
                                sheet.File = file;
                                sheet.Success = true;
                                result.Plotted++;
                            }
                        }
                        catch (Exception ex)
                        {
                            sheet.Message = ex.Message;
                            result.Failed++;
                            if (combine)
                            {
                                // Tệp gộp hỏng giữa chừng: dừng, báo các tờ còn lại chưa in.
                                for (int k = i + 1; k < jobs.Count; k++)
                                {
                                    result.Sheets.Add(new PlotSheetResult { Name = jobs[k].Name, Media = jobs[k].Media, Message = "Chưa in (tệp gộp bị dừng)." });
                                    result.Failed++;
                                }
                                break;
                            }
                        }
                        finally
                        {
                            dlg.PlotProgressPos = (int)(100.0 * (i + 1) / jobs.Count);
                        }
                    }

                    if (docOpen)
                    {
                        try { engine.EndDocument(null); } catch (Exception) { /* đã báo lỗi ở tờ */ }
                    }
                    dlg.PlotProgressPos = 100;
                    dlg.OnEndPlot();
                    engine.EndPlot(null);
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

            if (combine && result.Failed > 0) result.Files.Clear(); // tệp gộp không trọn vẹn
            return result;
        }

        private static PlotSettings BuildSettings(Transaction tr, PlotJob job, string device, string styleSheet, ref bool styleWarned,
                                                  ServiceContext context)
        {
            var lo = (Layout)tr.GetObject(job.LayoutId, OpenMode.ForRead);
            var ps = new PlotSettings(lo.ModelType);
            ps.CopyFrom(lo);
            var psv = PlotSettingsValidator.Current;
            psv.SetPlotConfigurationName(ps, device, job.Media);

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

        /// <summary>Tạo thư mục, xóa tệp cũ (tệp đang mở trong trình xem PDF → báo lỗi rõ ràng).</summary>
        private static void PrepareFile(string file)
        {
            var dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (!File.Exists(file)) return;
            try { File.Delete(file); }
            catch (IOException) { throw new ServiceException("Tệp " + file + " đang mở ở chương trình khác. Đóng tệp rồi in lại."); }
            catch (UnauthorizedAccessException) { throw new ServiceException("Không có quyền ghi đè " + file + "."); }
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
