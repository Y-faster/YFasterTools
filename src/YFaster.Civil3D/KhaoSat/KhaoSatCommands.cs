using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core;
using YFaster.Core.Export;
using YFaster.Core.KhaoSat;
using YFaster.Core.Services;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.Civil3D.KhaoSat.KhaoSatCommands))]

namespace YFaster.Civil3D.KhaoSat
{
    /// <summary>Lệnh giao diện nhóm Khảo sát: hỏi tham số, gọi dịch vụ headless, hiện kết quả.</summary>
    public sealed class KhaoSatCommands
    {
        private static readonly CultureInfo Cu = CultureInfo.CurrentCulture;

        [CommandMethod("YT_KS_NHAPDIEM")]
        [RibbonCommand(Discipline.KhaoSat, "Nhập\nđiểm đo", Glyph = "P", Order = 10,
            TooltipTitle = "Nhập điểm đo từ tệp TXT/CSV",
            Tooltip = "Đọc tệp điểm (STT X Y Z Mô tả, X = Bắc; tự nhận dạng cột và dấu phân cách), soát lỗi, tạo COGO point và Point Group.",
            Description = "Đọc tệp điểm đo TXT/CSV (mẫu VN 'STT X Y Z Mô tả' với X = Bắc, hoặc PNEZD/PENZD/NEZD/ENZD của Civil 3D; "
                + "phân cách phẩy/chấm phẩy/tab/khoảng trắng; có hoặc không có dòng tiêu đề), soát điểm (trùng tên, trùng vị trí, "
                + "cao độ trống/ngoài khoảng/đột biến), tạo COGO point và thêm vào Point Group (mặc định tên tệp). "
                + "StopOnErrors = true thì không tạo điểm khi có lỗi. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(ImportPointsService))]
        public void NhapDiem()
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            if (ed == null) return;
            string? file = Prompts.OpenFile("Chọn tệp điểm đo", Prompts.PointFileFilter);
            if (file == null) return;
            string? group = Prompts.Text(ed, "Tên Point Group", Path.GetFileNameWithoutExtension(file));
            if (group == null) return;

            var input = new ImportPointsInput { FilePath = file, PointGroupName = group };
            var res = Run(ed, "YT_KS_NHAPDIEM", () => ServiceRunner.Run(new ImportPointsService(), input));
            if (res == null) return;

            ed.WriteMessage("\n[YFaster] Đọc " + res.ParsedCount + " điểm (" + res.Order + ", " + res.Delimiter + "), "
                            + res.ParseErrors.Count + " dòng lỗi; soát: " + res.Check.ErrorCount + " lỗi, " + res.Check.WarningCount + " cảnh báo.");
            foreach (var n in res.Notes) ed.WriteMessage("\n[YFaster] " + n);
            if (res.ParseErrors.Count > 0 || res.Check.Issues.Count > 0)
                ShowIssues("Kết quả soát điểm khi nhập", Path.GetFileName(file), res.Check, res.ParseErrors);
        }

        [CommandMethod("YT_KS_CHUDIEM", CommandFlags.UsePickSet)]
        [RibbonCommand(Discipline.KhaoSat, "Chữ cao độ\nthành điểm", Glyph = "T", Order = 15,
            TooltipTitle = "Chuyển chữ cao độ thành COGO point",
            Tooltip = "Chọn TEXT/MTEXT ghi cao độ (Enter = mọi chữ trên layer chỉ định). Vị trí = điểm chèn chữ, cao độ = số ghi trên chữ.",
            Description = "Đọc TEXT/MTEXT trong Model Space (hoặc theo danh sách handle) có nội dung là một cao độ (chấp nhận định dạng MTEXT, "
                + "tiền tố Z/H/CĐ, dấu phẩy thập phân), lọc theo layer, tạo COGO point tại điểm chèn chữ (TEXT căn khác trái dưới: điểm căn; "
                + "MTEXT: Location) với cao độ = số ghi trên chữ, đưa vào Point Group (mặc định CHU_CAO_DO). Chạy soát điểm trước. "
                + "Nhãn đường đồng mức đã phá khối (layer C-TOPO-*) cũng đọc được nhưng điểm chỉ nằm dọc đường đồng mức. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(TextToPointsService))]
        public void ChuDiem()
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            if (ed == null) return;
            var filter = new SelectionFilter(new[]
            {
                new Autodesk.AutoCAD.DatabaseServices.TypedValue((int)Autodesk.AutoCAD.DatabaseServices.DxfCode.Start, "TEXT,MTEXT"),
            });
            var sel = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nChọn chữ cao độ (Enter = mọi chữ trong bản vẽ): " }, filter);
            if (sel.Status != PromptStatus.OK && sel.Status != PromptStatus.Error) return; // Error = chọn rỗng (Enter)
            var layers = Prompts.Layers(ed);
            if (layers == null) return;
            string? group = Prompts.Text(ed, "Tên Point Group", "CHU_CAO_DO");
            if (group == null) return;

            var input = new TextToPointsInput { Layers = layers, PointGroupName = group };
            if (sel.Status == PromptStatus.OK)
                input.Handles = sel.Value.GetObjectIds().Select(id => id.Handle.ToString()).ToList();
            var res = Run(ed, "YT_KS_CHUDIEM", () => ServiceRunner.Run(new TextToPointsService(), input));
            if (res == null) return;
            foreach (var n in res.Notes) ed.WriteMessage("\n[YFaster] " + n);
            if (res.Check.Issues.Count > 0)
                ShowIssues("Soát điểm tạo từ chữ cao độ", res.CreatedCount + " điểm đã tạo", res.Check, res.ParseErrors);
        }

        [CommandMethod("YT_KS_SOATDIEM")]
        [RibbonCommand(Discipline.KhaoSat, "Soát\nđiểm đo", Glyph = "✓", Order = 20,
            TooltipTitle = "Soát điểm đo",
            Tooltip = "Tìm điểm trùng tên, trùng vị trí, cao độ trống (0, -999), ngoài khoảng, đột biến so với lân cận. Không sửa bản vẽ.",
            Description = "Soát điểm đo từ tệp TXT/CSV hoặc COGO point trong bản vẽ (lọc theo Point Group): trùng tên, trùng vị trí "
                + "(cùng/khác cao độ, dung sai DuplicateTolerance), cao độ trống (0 hoặc <= -999), ngoài khoảng [ZMin, ZMax], "
                + "đột biến |Z − trung vị k điểm lân cận| > SpikeThreshold. Trả danh sách lỗi/cảnh báo kèm số dòng. Chỉ đọc.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(CheckPointsService))]
        public void SoatDiem()
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            if (ed == null) return;
            var src = Prompts.PointSource(ed);
            if (src == null) return;
            double? spike = Prompts.Double(ed, "Ngưỡng đột biến cao độ so với lân cận, m (0 = bỏ qua)", 1.0, false, out bool cancel);
            if (cancel) return;

            var input = new CheckPointsInput { Points = src };
            input.Options.SpikeThreshold = spike.HasValue && spike.Value > 0 ? spike : null;
            var res = Run(ed, "YT_KS_SOATDIEM", () => ServiceRunner.Run(new CheckPointsService(), input));
            if (res == null) return;

            var c = res.Check;
            ed.WriteMessage("\n[YFaster] " + c.PointCount + " điểm, Z " + c.MinElevation.ToString("0.00", Cu) + " – " + c.MaxElevation.ToString("0.00", Cu)
                            + ", khoảng cách điểm trung vị " + c.MedianSpacing.ToString("0.0", Cu) + " m: " + c.ErrorCount + " lỗi, " + c.WarningCount + " cảnh báo.");
            foreach (var n in res.Notes) ed.WriteMessage("\n[YFaster] " + n);
            if (c.Issues.Count == 0 && res.ParseErrors.Count == 0) return;
            ShowIssues("Soát điểm đo", src.Source == PointSource.Tep ? Path.GetFileName(src.FilePath ?? string.Empty)
                       : src.Source == PointSource.ChuCaoDo ? "Chữ cao độ trong bản vẽ" : "COGO point trong bản vẽ",
                       c, res.ParseErrors);
        }

        [CommandMethod("YT_KS_TAOMAT")]
        [RibbonCommand(Discipline.KhaoSat, "Dựng mặt\nTIN", Glyph = "▲", Order = 30,
            TooltipTitle = "Dựng mặt TIN từ điểm đo",
            Tooltip = "Dựng TinSurface từ tệp điểm hoặc COGO point, tự bỏ điểm cao độ trống và điểm trùng vị trí.",
            Description = "Tạo TinSurface mới (không ghi đè mặt có sẵn) từ điểm của tệp TXT/CSV hoặc COGO point (lọc theo Point Group). "
                + "Mặc định bỏ điểm cao độ trống (0, <= -999) và điểm trùng vị trí (giữ điểm đầu). Có thể giới hạn cạnh tam giác dài nhất "
                + "(MaxEdgeLength) và chọn Surface Style. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(BuildSurfaceService))]
        public void TaoMat()
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            if (ed == null) return;
            var src = Prompts.PointSource(ed);
            if (src == null) return;
            string? name = Prompts.Text(ed, "Tên mặt", "TN");
            if (name == null) return;
            double? edge = Prompts.Double(ed, "Cạnh tam giác dài nhất, m (Enter = không giới hạn)", null, true, out bool cancel);
            if (cancel) return;

            var input = new BuildSurfaceInput { Points = src, SurfaceName = name, MaxEdgeLength = edge };
            var res = Run(ed, "YT_KS_TAOMAT", () => ServiceRunner.Run(new BuildSurfaceService(), input));
            if (res == null) return;
            foreach (var n in res.Notes) ed.WriteMessage("\n[YFaster] " + n);
        }

        [CommandMethod("YT_KS_BANGTOADO")]
        [RibbonCommand(Discipline.KhaoSat, "Bảng\ntọa độ", Glyph = "XY", Order = 40,
            TooltipTitle = "Bảng tọa độ điểm",
            Tooltip = "Lập bảng STT / Tên / X (Bắc) / Y (Đông) / Cao độ / Mô tả từ tệp hoặc COGO point, xuất Excel.",
            Description = "Lập bảng tọa độ điểm theo quy ước trắc địa VN (X = Bắc, Y = Đông) từ tệp TXT/CSV hoặc COGO point "
                + "(lọc theo Point Group), tùy chọn sắp theo tên (thứ tự tự nhiên). ExcelPath khác rỗng thì ghi tệp .xlsx có định dạng số. "
                + "Không sửa bản vẽ.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(CoordinateTableService))]
        public void BangToaDo()
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            if (ed == null) return;
            var src = Prompts.PointSource(ed);
            if (src == null) return;
            bool? sort = Prompts.YesNo(ed, "Sắp xếp theo tên điểm?", false);
            if (sort == null) return;

            var input = new CoordinateTableInput { Points = src, SortByName = sort.Value };
            var res = Run(ed, "YT_KS_BANGTOADO", () => ServiceRunner.Run(new CoordinateTableService(), input));
            if (res == null || res.Count == 0) return;

            var rows = res.Rows.Select(r => (IReadOnlyList<string>)new[]
            {
                r.No.ToString(Cu), r.Name, r.X.ToString("0.000", Cu), r.Y.ToString("0.000", Cu), r.Z.ToString("0.000", Cu), r.Description,
            }).ToList();
            HostInfo.ApplyThemeToUi();
            var form = new TableResultForm("Bảng tọa độ điểm", res.Count + " điểm. X hướng Bắc, Y hướng Đông.",
                                                  CoordinateTable.Headers, rows, string.Empty);
            {
                form.ExcelWorkbookFactory = () =>
                {
                    var wb = new XlsxWorkbook();
                    CoordinateTable.ToSheet(wb, res.Rows, input.Title, input.CoordinateDecimals, input.ElevationDecimals);
                    return wb;
                };
                // Nhấp đúp dòng: phóng tới điểm (cột X là Bắc = Y bản vẽ).
                ResultDialogs.ZoomOnRowPoint(form.Grid, form, i =>
                    i >= 0 && i < res.Rows.Count ? new Point2d(res.Rows[i].Y, res.Rows[i].X) : (Point2d?)null, 10);
                ResultDialogs.Show(form);
            }
        }

        // ---------- dùng chung ----------

        internal static T? Run<T>(Editor ed, string command, Func<T> run) where T : class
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

        private static readonly string[] IssueHeaders = { "Mức", "Loại", "Điểm", "Dòng", "X (Bắc)", "Y (Đông)", "Cao độ", "Điểm liên quan", "Nội dung" };

        private static void ShowIssues(string title, string subtitle, PointCheckResult check, List<PointParseError> parseErrors)
        {
            var rows = new List<IReadOnlyList<string>>();
            foreach (var e in parseErrors)
                rows.Add(new[] { "Lỗi", "Dòng không đọc được", string.Empty, e.Line.ToString(Cu), string.Empty, string.Empty, string.Empty, string.Empty, e.Reason + " | " + e.Text });
            foreach (var i in check.Issues)
                rows.Add(new[]
                {
                    i.Severity == IssueSeverity.Loi ? "Lỗi" : "Cảnh báo", PointChecker.KindText(i.Kind), i.PointName,
                    i.Line > 0 ? i.Line.ToString(Cu) : string.Empty,
                    i.Northing.ToString("0.000", Cu), i.Easting.ToString("0.000", Cu), i.Elevation.ToString("0.000", Cu),
                    i.RelatedPoint, i.Message,
                });
            HostInfo.ApplyThemeToUi();
            var form = new TableResultForm(title, subtitle, IssueHeaders, rows,
                       (check.ErrorCount + parseErrors.Count) + " lỗi, " + check.WarningCount + " cảnh báo / " + check.PointCount + " điểm");
            {
                // Nhấp đúp dòng: phóng tới điểm (X bản vẽ = Đông, Y bản vẽ = Bắc). Dòng lỗi đọc tệp không có tọa độ.
                int skip = parseErrors.Count;
                ResultDialogs.ZoomOnRowPoint(form.Grid, form, i =>
                {
                    int k = i - skip;
                    if (k < 0 || k >= check.Issues.Count) return null;
                    return new Point2d(check.Issues[k].Easting, check.Issues[k].Northing);
                }, 10);
                ResultDialogs.Show(form);
            }
        }
    }
}
