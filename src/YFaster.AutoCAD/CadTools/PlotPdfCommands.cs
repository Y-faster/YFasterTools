using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Core;
using YFaster.Core.Cad;
using YFaster.Core.Services;
using YFaster.UI.Cad;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Document = Autodesk.AutoCAD.ApplicationServices.Document;

[assembly: CommandClass(typeof(YFaster.AutoCAD.CadTools.PlotPdfCommands))]

namespace YFaster.AutoCAD.CadTools
{
    /// <summary>YT_IN_PDF: in PDF hàng loạt theo layout hoặc theo khung tên trong Model.</summary>
    public sealed class PlotPdfCommands
    {
        [CommandMethod("YT_IN_PDF")]
        [RibbonCommand(Discipline.InAn, "In PDF\nhàng loạt", Glyph = "PDF", Order = 10,
            TooltipTitle = "In PDF hàng loạt",
            Tooltip = "In mọi layout, hoặc mọi khung tên (Model và layout, kể cả XREF), ra PDF: tự chọn khổ giấy theo khung, gộp 1 tệp hoặc mỗi tờ 1 tệp.",
            Description = "In PDF bằng máy in PDF (mặc định DWG To PDF.pc3). Source = Layouts: in các layout theo thứ tự tab, giữ thiết lập "
                + "trang của layout, chỉ đổi máy in. Source = ModelFrames: mỗi block hoặc XREF khung tên trong Model và các layout là một tờ (một layout dàn nhiều khung được), vùng in = khung, khổ giấy "
                + "khớp theo kích thước định nghĩa block, in vừa khổ. Gộp 1 tệp nhiều trang hoặc mỗi tờ 1 tệp, tên tệp theo mẫu {BanVe} {Layout} "
                + "{STT} {TT:THE}. Không sửa đối tượng; tạm đổi layout hiện hành khi in rồi trả lại.",
            Access = CommandAccess.Write,
            Service = typeof(PlotPdfService))]
        public void InPdf()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var ed = doc.Editor;
            var settings = CadSettings.Load(CadSettings.DefaultPath, out var settingsError);
            if (settingsError != null) ed.WriteMessage("\n[YFaster] " + settingsError);

            HostInfo.ApplyThemeToUi();
            PlotPdfInput input;
            using (var form = new PlotPdfForm(settings, PdfPlotter.CachedDevices(), PdfPlotter.StyleSheets(),
                                              Path.GetFileNameWithoutExtension(doc.Name), DrawingFolder(doc.Name)))
            {
                form.LoadSheets = (source, filter, order, device, defaultPaper) =>
                    PlotPdfService.Preview(new PlotPdfInput
                    {
                        Source = source,
                        FrameBlockFilter = filter,
                        Order = order,
                        Device = device,
                        DefaultMedia = defaultPaper,
                    });
                form.PickFrameBlockName = owner => PickFrameName(ed, owner);
                form.DeviceListProvider = PdfPlotter.Devices;
                if (AcApp.ShowModalDialog(form) != System.Windows.Forms.DialogResult.OK || form.Result == null) return;
                input = form.Result;

                // Nhớ lựa chọn cho lần sau
                try { form.Settings.Save(); }
                catch (System.Exception ex) { Log.Error("Không lưu được cài đặt in PDF", ex); }
                settings = form.Settings;
            }

            PlotPdfResult res;
            try
            {
                var run = PlotPdfService.PlotInteractive(input);
                foreach (var m in run.Messages) ed.WriteMessage("\n[YFaster] " + m.Text);
                res = run.Result;
            }
            catch (ServiceException ex)
            {
                ed.WriteMessage("\n[YFaster] " + ex.Message);
                return;
            }
            catch (System.Exception ex)
            {
                Log.Error("YT_IN_PDF thất bại", ex);
                return;
            }

            ed.WriteMessage("\n[YFaster] In xong {0} tờ{1}. {2}", res.Plotted, res.Failed > 0 ? ", lỗi " + res.Failed + " tờ" : string.Empty,
                            res.Files.Count == 1 ? res.Files[0] : res.Files.Count + " tệp");

            if (res.Failed > 0)
            {
                var rows = res.Sheets.Select(s => (IReadOnlyList<string>)new[]
                {
                    s.Name, PaperMatcher.Describe(s.Media), s.Success ? "Đạt" : "Lỗi", s.Success ? s.File : s.Message,
                }).ToList();
                using (var f = new TableResultForm("Kết quả in PDF", "Một số tờ in lỗi. Xem cột Ghi chú.",
                                                   new[] { "Tờ", "Khổ giấy", "Kết quả", "Tệp / Ghi chú" }, rows,
                                                   "Đạt " + res.Plotted + ", lỗi " + res.Failed))
                    AcApp.ShowModalDialog(f);
            }

            if (settings.OpenFolderAfterPlot && res.Files.Count > 0)
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + res.Files[0] + "\"") { UseShellExecute = true }); }
                catch (System.Exception) { /* không mở được Explorer: bỏ qua */ }
            }
        }

        /// <summary>Ẩn form modal, cho người dùng chọn 1 block trên bản vẽ, trả tên hiệu lực.</summary>
        private static string? PickFrameName(Editor ed, System.Windows.Forms.IWin32Window owner)
        {
            PromptEntityResult r;
            using (var ui = ed.StartUserInteraction(owner.Handle))
            {
                var opt = new PromptEntityOptions("\nChọn một khung tên mẫu (block hoặc XREF): ");
                opt.SetRejectMessage("\nPhải là block.");
                opt.AddAllowedClass(typeof(BlockReference), false);
                r = ed.GetEntity(opt);
                ui.End();
            }
            if (r.Status != PromptStatus.OK) return null;
            using (var tr = ed.Document.TransactionManager.StartOpenCloseTransaction())
            {
                var br = (BlockReference)tr.GetObject(r.ObjectId, OpenMode.ForRead);
                return CadBlockReader.EffectiveDefinition(tr, br).Name;
            }
        }

        private static string DrawingFolder(string docName)
        {
            try
            {
                string? dir = Path.GetDirectoryName(docName);
                return string.IsNullOrEmpty(dir) || !Directory.Exists(dir)
                    ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : dir!;
            }
            catch (ArgumentException) { return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); }
        }
    }

    /// <summary>Dịch vụ headless của YT_IN_PDF.</summary>
    public sealed class PlotPdfService : CommandService<PlotPdfInput, PlotPdfResult>
    {
        public override string CommandName => "YT_IN_PDF";
        // Không sửa đối tượng, nhưng tạm đổi layout hiện hành khi in nên coi là lệnh ghi (Transaction được Commit).
        public override CommandAccess Access => CommandAccess.Write;

        /// <summary>Danh sách tờ dự kiến (không in). Tham số trống lấy theo cài đặt.</summary>
        public static List<PlotSheetInfo> Preview(PlotPdfInput input)
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument ?? throw new ServiceException("Không có bản vẽ nào đang mở.");
            var settings = CadSettings.Load();
            Resolve(input, settings);
            var medias = PdfPlotter.MediaList(input.Device);
            string defMedia = DefaultMedia(medias, input.DefaultMedia);
            using (doc.LockDocument())
            using (var tr = doc.TransactionManager.StartTransaction())
            {
                var jobs = PdfPlotter.Plan(tr, doc.Database, input, medias, defMedia);
                tr.Abort();
                return jobs.Select(j => j.ToInfo()).ToList();
            }
        }

        /// <summary>Kế hoạch in: các tờ, tệp đích, gộp hay không.</summary>
        internal sealed class Prepared
        {
            public List<PlotJob> Jobs = new List<PlotJob>();
            public List<string> Files = new List<string>();
            public bool Combine;
            public string DocName = string.Empty;
            public string Device = string.Empty;
            public string StyleSheet = string.Empty;
        }

        private static Prepared Prepare(Transaction tr, Document doc, PlotPdfInput input)
        {
            var settings = CadSettings.Load();
            Resolve(input, settings);
            var p = new Prepared { Combine = input.CombineToOneFile ?? settings.CombineToOneFile, Device = input.Device, StyleSheet = input.StyleSheet };

            var medias = PdfPlotter.MediaList(input.Device);
            string defMedia = DefaultMedia(medias, input.DefaultMedia);
            p.Jobs = PdfPlotter.Plan(tr, doc.Database, input, medias, defMedia);
            if (p.Jobs.Count == 0)
                throw new ServiceException(input.Source == PlotSource.Layouts ? "Bản vẽ không có layout giấy." : "Không tìm thấy khung tên nào (Model và layout).");

            p.DocName = Path.GetFileNameWithoutExtension(doc.Name);
            string folder = input.OutputFolder;
            if (string.IsNullOrWhiteSpace(folder))
            {
                string? dir = null;
                try { dir = Path.GetDirectoryName(doc.Name); } catch (ArgumentException) { }
                folder = string.IsNullOrEmpty(dir) || !Directory.Exists(dir)
                    ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : dir!;
            }

            if (p.Combine)
            {
                p.Files = new List<string> { Path.Combine(folder, FileNamePattern.Sanitize(p.DocName) + ".pdf") };
            }
            else
            {
                var jobs = p.Jobs;
                var names = jobs.Select((j, i) => FileNamePattern.Format(input.FileNamePattern, p.DocName, j.LayoutName, i + 1, jobs.Count, j.Attributes));
                p.Files = FileNamePattern.MakeUnique(names).Select(n => Path.Combine(folder, n + ".pdf")).ToList();
            }
            return p;
        }

        protected override PlotPdfResult Execute(PlotPdfInput input, ServiceContext context)
        {
            var ctx = context as AcadServiceContext ?? throw new ServiceException(CommandName + " cần chạy trong AutoCAD.");
            var p = Prepare(ctx.Transaction, ctx.Document, input);

            if (context.DryRun)
            {
                var dry = new PlotPdfResult();
                for (int i = 0; i < p.Jobs.Count; i++)
                    dry.Sheets.Add(new PlotSheetResult { Name = p.Jobs[i].Name, Media = p.Jobs[i].Media, MediaMatched = p.Jobs[i].MediaMatched, File = p.Combine ? p.Files[0] : p.Files[i], Message = "Chạy thử: chưa in." });
                dry.Files = p.Files.Distinct().ToList();
                return dry;
            }

            foreach (var j in p.Jobs.Where(j => !string.IsNullOrEmpty(j.Note))) context.Info(j.Name + ": " + j.Note);
            return PdfPlotter.Plot(ctx.Database, p.DocName, p.Jobs, p.Files, p.Combine, p.Device, p.StyleSheet, context);
        }

        /// <summary>
        /// In từ lệnh YT_IN_PDF: lập kế hoạch trong một giao dịch rồi đóng nó, sau đó mới đổi layout và in
        /// khi KHÔNG còn giao dịch nào mở. Đổi layout hiện hành trong lúc một giao dịch đang mở có thể làm viewport
        /// mất trạng thái đóng băng layer riêng (VP Freeze) khi in. Ghi nhật ký như ServiceRunner.
        /// </summary>
        internal static ServiceRunResult<PlotPdfResult> PlotInteractive(PlotPdfInput input)
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument ?? throw new ServiceException("Không có bản vẽ nào đang mở.");
            var entry = new JournalEntry
            {
                Time = DateTime.Now,
                CommandName = "YT_IN_PDF",
                Access = CommandAccess.Write,
                InputJson = SafeJson(input),
            };
            var context = new ServiceContext();
            try
            {
                Prepared p;
                using (doc.LockDocument())
                {
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        p = Prepare(tr, doc, input);
                        tr.Abort();
                    }
                    foreach (var j in p.Jobs.Where(j => !string.IsNullOrEmpty(j.Note))) context.Info(j.Name + ": " + j.Note);
                    var res = PdfPlotter.Plot(doc.Database, p.DocName, p.Jobs, p.Files, p.Combine, p.Device, p.StyleSheet, context);
                    entry.Success = true;
                    entry.MessageCount = context.Messages.Count;
                    return new ServiceRunResult<PlotPdfResult>(res, context.Messages);
                }
            }
            catch (System.Exception ex)
            {
                entry.Success = false;
                entry.Error = ex.GetType().Name + ": " + ex.Message;
                throw;
            }
            finally
            {
                OperationJournal.Add(entry);
            }
        }

        private static string? SafeJson(object o)
        {
            try { return YFaster.Core.Json.JsonDto.Serialize(o, false); }
            catch (System.Exception) { return null; }
        }

        /// <summary>Điền giá trị trống từ cài đặt.</summary>
        private static void Resolve(PlotPdfInput input, CadSettings s)
        {
            if (string.IsNullOrWhiteSpace(input.Device)) input.Device = s.PdfDevice;
            if (string.IsNullOrWhiteSpace(input.StyleSheet)) input.StyleSheet = s.PlotStyle;
            if (string.IsNullOrWhiteSpace(input.DefaultMedia)) input.DefaultMedia = s.DefaultPaper;
            if (string.IsNullOrWhiteSpace(input.OutputFolder)) input.OutputFolder = s.OutputFolder;
            if (string.IsNullOrWhiteSpace(input.FileNamePattern)) input.FileNamePattern = s.FileNamePattern;
            if (string.IsNullOrWhiteSpace(input.FrameBlockFilter)) input.FrameBlockFilter = s.EffectivePlotFrameNames;
        }

        private static string DefaultMedia(List<string> medias, string wanted)
        {
            var m = PaperMatcher.FindByName(medias, wanted) ?? PaperMatcher.FindByName(medias, "A3") ?? medias.FirstOrDefault();
            return m ?? throw new ServiceException("Máy in PDF không có khổ giấy nào.");
        }
    }
}
