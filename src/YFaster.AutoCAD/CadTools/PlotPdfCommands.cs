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

            // Không modal (quy tắc 17/12): bấm In PDF thì form đóng, việc in chạy trong ngữ cảnh lệnh của bản vẽ này.
            UiHost.ShowModeless(() =>
            {
                var form = new PlotPdfForm(settings, PdfPlotter.CachedDevices(), PdfPlotter.StyleSheets(),
                                           Path.GetFileNameWithoutExtension(doc.Name), DrawingFolder(doc.Name));
                form.LoadSheets = (source, filter, order, device, defaultPaper) =>
                {
                    UiHost.EnsureActive(doc);
                    using (doc.LockDocument())
                        return PlotPdfService.Preview(new PlotPdfInput
                        {
                            Source = source,
                            FrameBlockFilter = filter,
                            Order = order,
                            Device = device,
                            DefaultMedia = defaultPaper,
                        });
                };
                form.PickFrameBlockName = owner =>
                {
                    UiHost.EnsureActive(doc);
                    using (doc.LockDocument())
                        return PickFrameName(ed, owner);
                };
                form.DeviceListProvider = PdfPlotter.Devices;
                return form;
            }, form =>
            {
                if (form.Result == null) return null;
                var input = form.Result;
                var chosen = form.Settings;
                // Nhớ lựa chọn cho lần sau
                try { chosen.SaveKeepingTemplates(CadSettings.DefaultPath); }
                catch (System.Exception ex) { Log.Error("Không lưu được cài đặt in PDF", ex); }
                return () => Plot(ed, input, chosen);
            });
        }

        private static void Plot(Editor ed, PlotPdfInput input, CadSettings settings)
        {
            PlotPdfResult res;
            try
            {
                res = ServiceRunner.Run(new PlotPdfService(), input);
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
                UiHost.Show(new TableResultForm("Kết quả in PDF", "Một số tờ in lỗi. Xem cột Ghi chú.",
                                                new[] { "Tờ", "Khổ giấy", "Kết quả", "Tệp / Ghi chú" }, rows,
                                                "Đạt " + res.Plotted + ", lỗi " + res.Failed));
            }

            if (settings.OpenFolderAfterPlot && res.Files.Count > 0)
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + res.Files[0] + "\"") { UseShellExecute = true }); }
                catch (System.Exception) { /* không mở được Explorer: bỏ qua */ }
            }
        }

        /// <summary>Ẩn form, cho người dùng chọn 1 block trên bản vẽ, trả tên hiệu lực.</summary>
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

        protected override PlotPdfResult Execute(PlotPdfInput input, ServiceContext context)
        {
            var ctx = context as AcadServiceContext ?? throw new ServiceException(CommandName + " cần chạy trong AutoCAD.");
            var settings = CadSettings.Load();
            Resolve(input, settings);
            bool combine = input.CombineToOneFile ?? settings.CombineToOneFile;

            var medias = PdfPlotter.MediaList(input.Device);
            string defMedia = DefaultMedia(medias, input.DefaultMedia);
            var jobs = PdfPlotter.Plan(ctx.Transaction, ctx.Database, input, medias, defMedia);
            if (jobs.Count == 0)
                throw new ServiceException(input.Source == PlotSource.Layouts ? "Bản vẽ không có layout giấy." : "Không tìm thấy khung tên nào (Model và layout).");

            string docName = Path.GetFileNameWithoutExtension(ctx.Document.Name);
            string folder = input.OutputFolder;
            if (string.IsNullOrWhiteSpace(folder))
            {
                string? dir = null;
                try { dir = Path.GetDirectoryName(ctx.Document.Name); } catch (ArgumentException) { }
                folder = string.IsNullOrEmpty(dir) || !Directory.Exists(dir)
                    ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : dir!;
            }

            List<string> files;
            if (combine)
            {
                files = new List<string> { Path.Combine(folder, FileNamePattern.Sanitize(docName) + ".pdf") };
            }
            else
            {
                var names = jobs.Select((j, i) => FileNamePattern.Format(input.FileNamePattern, docName, j.LayoutName, i + 1, jobs.Count, j.Attributes));
                files = FileNamePattern.MakeUnique(names).Select(n => Path.Combine(folder, n + ".pdf")).ToList();
            }

            if (context.DryRun)
            {
                var dry = new PlotPdfResult();
                for (int i = 0; i < jobs.Count; i++)
                    dry.Sheets.Add(new PlotSheetResult { Name = jobs[i].Name, Media = jobs[i].Media, MediaMatched = jobs[i].MediaMatched, File = combine ? files[0] : files[i], Message = "Chạy thử: chưa in." });
                dry.Files = files.Distinct().ToList();
                return dry;
            }

            foreach (var j in jobs.Where(j => !string.IsNullOrEmpty(j.Note))) context.Info(j.Name + ": " + j.Note);
            return PdfPlotter.Plot(ctx.Transaction, ctx.Database, docName, jobs, files, combine, input.Device, input.StyleSheet, context);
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
