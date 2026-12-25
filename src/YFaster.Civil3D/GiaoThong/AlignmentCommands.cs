using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Core;
using YFaster.Core.GiaoThong;
using YFaster.Core.Services;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.Civil3D.GiaoThong.AlignmentCommands))]

namespace YFaster.Civil3D.GiaoThong
{
    /// <summary>Lệnh giao diện của nhóm Giao thông: chỉ thu tham số, gọi dịch vụ, hiển thị kết quả.</summary>
    public sealed class AlignmentCommands
    {
        private static readonly string[] Headers = { "Tên tuyến", "Lý trình đầu", "Lý trình cuối", "Chiều dài (m)", "Loại" };

        [CommandMethod("YT_C3D_TUYEN")]
        [RibbonCommand(Discipline.GiaoThong, "Danh sách\ntuyến", Glyph = "A", Order = 10,
            TooltipTitle = "Danh sách tuyến (Alignment)",
            Tooltip = "Liệt kê mọi Alignment trong bản vẽ: lý trình đầu, cuối, chiều dài. Sao chép sang Excel được.",
            Description = "Liệt kê mọi tuyến (Alignment) Civil 3D trong bản vẽ hiện hành: tên, lý trình đầu, lý trình cuối "
                + "(số mét và dạng Km0+000.00), chiều dài (m), loại tuyến; tổng số tuyến và tổng chiều dài. "
                + "Có thể lọc theo một phần tên tuyến (NameContains). Chỉ đọc, không sửa bản vẽ.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(AlignmentListService))]
        public void DanhSachTuyen()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var ed = doc.Editor;

            AlignmentListResult result;
            try
            {
                result = ServiceRunner.Run(new AlignmentListService(), new AlignmentListInput());
            }
            catch (ServiceException ex)
            {
                ed.WriteMessage("\n[YFaster] " + ex.Message);
                return;
            }
            catch (System.Exception ex)
            {
                Log.Error("YT_C3D_TUYEN thất bại", ex);
                return;
            }

            string total = result.TotalLength.ToString("N2", CultureInfo.CurrentCulture);
            ed.WriteMessage("\n[YFaster] " + result.Count + " tuyến, tổng chiều dài " + total + " m");
            if (result.Items.Count == 0) return;

            var rows = result.Items
                .Select(a => (IReadOnlyList<string>)new[]
                {
                    a.Name,
                    a.StartStationText,
                    a.EndStationText,
                    a.Length.ToString("N2", CultureInfo.CurrentCulture),
                    a.Type,
                })
                .ToList();

            HostInfo.ApplyThemeToUi();
            var form = new TableResultForm(
                "Danh sách tuyến", result.Count + " Alignment trong bản vẽ.",
                Headers, rows, "Tổng chiều dài: " + total + " m");
            {
                // Nhấp đúp dòng: phóng tới cả tuyến.
                ResultDialogs.ZoomOnRow(form.Grid, form, i => i >= 0 && i < result.Items.Count ? AlignmentZoom.Extents(doc, result.Items[i].Name) : null);
                ResultDialogs.Show(form);
            }
        }
    }
}
