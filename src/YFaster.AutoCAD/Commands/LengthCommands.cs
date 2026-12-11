using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.Core;
using YFaster.Core.Services;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.AutoCAD.Commands.LengthCommands))]

namespace YFaster.AutoCAD.Commands
{
    /// <summary>
    /// Lệnh mẫu để kiểm chứng khung: thống kê tổng chiều dài đối tượng theo layer.
    /// Ứng dụng: bóc chiều dài ống cấp/thoát nước, cáp điện, bó vỉa... vẽ theo layer.
    /// </summary>
    public sealed class LengthCommands
    {
        private static readonly string[] Headers = { "Layer", "Số đối tượng", "Tổng chiều dài" };

        [CommandMethod("YT_TONGDAI", CommandFlags.UsePickSet)]
        [RibbonCommand(Discipline.ThongKe, "Tổng\nchiều dài", Glyph = "Σ", Order = 10,
            TooltipTitle = "Thống kê chiều dài theo layer",
            Tooltip = "Chọn Line, Arc, Circle, Polyline, Spline, Ellipse. Kết quả nhóm theo layer, sao chép sang Excel được.",
            Description = "Người dùng chọn Line, Arc, Circle, Polyline, Spline, Ellipse trên bản vẽ (có dùng tập chọn sẵn); "
                + "lệnh cộng chiều dài theo layer và hiện bảng Layer / Số đối tượng / Tổng chiều dài (đơn vị bản vẽ). "
                + "Chưa có dịch vụ headless vì đầu vào là thao tác chọn đối tượng tương tác; AI agent chưa gọi được lệnh này.",
            Access = CommandAccess.ReadOnly)]
        public void TongChieuDai()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var ed = doc.Editor;

            var filter = new SelectionFilter(new[]
            {
                new TypedValue((int)DxfCode.Start, "LINE,ARC,CIRCLE,LWPOLYLINE,POLYLINE,SPLINE,ELLIPSE"),
            });
            var opts = new PromptSelectionOptions { MessageForAdding = "\nChọn đối tượng cần tính chiều dài: " };
            var sel = ed.GetSelection(opts, filter);
            if (sel.Status != PromptStatus.OK) return;

            var items = new List<LengthItem>();
            using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in sel.Value.GetObjectIds())
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is Curve curve)
                    {
                        try
                        {
                            double len = curve.GetDistanceAtParameter(curve.EndParam) - curve.GetDistanceAtParameter(curve.StartParam);
                            items.Add(new LengthItem(curve.Layer, curve.GetRXClass().DxfName, len));
                        }
                        catch (System.Exception)
                        {
                            // Đường cong suy biến (độ dài 0, polyline 3D lỗi...) -> bỏ qua
                        }
                    }
                }
                tr.Commit();
            }

            var groups = LengthSummary.ByLayer(items);
            double total = LengthSummary.Total(groups);
            int prec = System.Convert.ToInt32(AcApp.GetSystemVariable("LUPREC"));
            string F(double v) => v.ToString("N" + prec, CultureInfo.CurrentCulture);

            ed.WriteMessage("\n[YFaster] {0} đối tượng, {1} layer, tổng chiều dài = {2}", items.Count, groups.Count, F(total));

            var rows = groups.Select(g => (IReadOnlyList<string>)new[] { g.Layer, g.Count.ToString(CultureInfo.CurrentCulture), F(g.TotalLength) }).ToList();
            HostInfo.ApplyThemeToUi();
            using (var form = new TableResultForm(
                "Thống kê chiều dài theo layer",
                items.Count + " đối tượng được chọn. Đơn vị theo bản vẽ (INSUNITS).",
                Headers, rows, "Tổng cộng: " + F(total)))
            {
                AcApp.ShowModalDialog(form);
            }
        }
    }
}
