using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Core;
using YFaster.Core.Services;
using YFaster.Core.ThongKe;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.AutoCAD.Commands.LengthCommands))]

namespace YFaster.AutoCAD.Commands
{
    /// <summary>
    /// Thống kê chiều dài/diện tích theo layer. Ứng dụng: bóc chiều dài ống, cáp, bó vỉa; diện tích lô đất, mặt đường,
    /// thảm cỏ... vẽ theo layer. Lệnh hỏi chọn đối tượng rồi gọi dịch vụ headless với danh sách handle.
    /// </summary>
    public sealed class LengthCommands
    {
        [CommandMethod("YT_TONGDAI", CommandFlags.UsePickSet)]
        [RibbonCommand(Discipline.ThongKe, "Tổng\nchiều dài", Glyph = "Σ", Order = 10,
            TooltipTitle = "Thống kê chiều dài theo layer",
            Tooltip = "Chọn Line, Arc, Circle, Polyline, Spline, Ellipse. Kết quả nhóm theo layer, xuất Excel được.",
            Description = "Cộng chiều dài Line/Arc/Circle/Polyline/Spline/Ellipse theo layer (đơn vị bản vẽ). Handles = danh sách handle "
                + "đối tượng (rỗng = toàn bộ Model Space), Layers = chỉ lấy các layer này (rỗng = mọi layer). Trả nhóm Layer / Số đối tượng / Tổng. Chỉ đọc.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(LengthByLayerService))]
        public void TongChieuDai() => Run("YT_TONGDAI", "LINE,ARC,CIRCLE,LWPOLYLINE,POLYLINE,SPLINE,ELLIPSE",
                                          "\nChọn đối tượng cần tính chiều dài: ", new LengthByLayerService(),
                                          "Thống kê chiều dài theo layer", "Tổng chiều dài");

        [CommandMethod("YT_DIENTICH", CommandFlags.UsePickSet)]
        [RibbonCommand(Discipline.ThongKe, "Tổng\ndiện tích", Glyph = "□", Order = 20,
            TooltipTitle = "Thống kê diện tích theo layer",
            Tooltip = "Chọn polyline/đường khép kín, hatch, region. Cộng diện tích theo layer, xuất Excel được.",
            Description = "Cộng diện tích đường cong khép kín (Polyline, Circle, Ellipse, Spline), Hatch và Region theo layer (đơn vị bản vẽ²). "
                + "Đường hở bị bỏ qua. Handles rỗng = toàn bộ Model Space; Layers lọc theo layer. Chỉ đọc.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(AreaByLayerService))]
        public void TongDienTich() => Run("YT_DIENTICH", "LWPOLYLINE,POLYLINE,CIRCLE,ELLIPSE,SPLINE,HATCH,REGION",
                                          "\nChọn đối tượng cần tính diện tích: ", new AreaByLayerService(),
                                          "Thống kê diện tích theo layer", "Tổng diện tích");

        private static void Run(string command, string dxfFilter, string prompt, CommandService<LayerStatsInput, LayerStatsResult> service,
                                string title, string totalHeader)
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var ed = doc.Editor;

            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, dxfFilter) });
            var sel = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = prompt }, filter);
            if (sel.Status != PromptStatus.OK) return;

            var input = new LayerStatsInput { Handles = sel.Value.GetObjectIds().Select(id => id.Handle.ToString()).ToList() };
            LayerStatsResult res;
            try
            {
                res = ServiceRunner.Run(service, input);
            }
            catch (ServiceException ex)
            {
                ed.WriteMessage("\n[YFaster] " + ex.Message);
                return;
            }
            catch (System.Exception ex)
            {
                Log.Error(command + " thất bại", ex);
                return;
            }

            int prec = System.Convert.ToInt32(AcApp.GetSystemVariable("LUPREC"));
            string F(double v) => v.ToString("N" + prec, CultureInfo.CurrentCulture);

            ed.WriteMessage("\n[YFaster] {0} đối tượng, {1} layer, {2} = {3}{4}", res.ObjectCount, res.Groups.Count,
                            totalHeader.ToLowerInvariant(), F(res.Total), res.Skipped > 0 ? " (bỏ qua " + res.Skipped + " đối tượng)" : string.Empty);

            var headers = new[] { "Layer", "Số đối tượng", totalHeader };
            var rows = res.Groups.Select(g => (IReadOnlyList<string>)new[] { g.Layer, g.Count.ToString(CultureInfo.CurrentCulture), F(g.Total) }).ToList();
            HostInfo.ApplyThemeToUi();
            using (var form = new TableResultForm(title,
                       res.ObjectCount + " đối tượng được tính. Đơn vị theo bản vẽ (INSUNITS).",
                       headers, rows, "Tổng cộng: " + F(res.Total)))
            {
                AcApp.ShowModalDialog(form);
            }
        }
    }
}
