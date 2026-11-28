using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using YFaster.Core;
using YFaster.UI.Themes;
using YFaster.UI.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.Civil3D.AlignmentCommands))]

namespace YFaster.Civil3D
{
    /// <summary>Lệnh mẫu Civil 3D: liệt kê các tuyến (Alignment) với lý trình đầu/cuối và chiều dài.</summary>
    public sealed class AlignmentCommands
    {
        private static readonly string[] Headers = { "Tên tuyến", "Lý trình đầu", "Lý trình cuối", "Chiều dài (m)", "Loại" };

        [CommandMethod("YF_C3D_TUYEN")]
        [RibbonCommand(Discipline.GiaoThong, "Danh sách\ntuyến", Glyph = "A", Order = 10, RequiresCivil3D = true,
            TooltipTitle = "Danh sách tuyến (Alignment)",
            Tooltip = "Liệt kê mọi Alignment trong bản vẽ: lý trình đầu, cuối, chiều dài. Sao chép sang Excel được.")]
        public void DanhSachTuyen()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var civilDoc = CivilApplication.ActiveDocument;

            var rows = new List<IReadOnlyList<string>>();
            double total = 0;
            using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in civilDoc.GetAlignmentIds())
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Alignment al)) continue;
                    total += al.Length;
                    rows.Add(new[]
                    {
                        al.Name,
                        StationFormatter.Format(al.StartingStation),
                        StationFormatter.Format(al.EndingStation),
                        al.Length.ToString("N2", CultureInfo.CurrentCulture),
                        al.AlignmentType.ToString(),
                    });
                }
                tr.Commit();
            }

            doc.Editor.WriteMessage("\n[YFaster] {0} tuyến, tổng chiều dài {1:N2} m", rows.Count, total);
            if (rows.Count == 0) return;

            ThemeManager.IsDark = System.Convert.ToInt32(AcApp.GetSystemVariable("COLORTHEME")) == 0;
            AcApp.ShowModalWindow(new TableResultWindow(
                "Danh sách tuyến", rows.Count + " Alignment trong bản vẽ.",
                Headers, rows.OrderBy(r => r[0]).ToList(), "Tổng chiều dài: " + total.ToString("N2", CultureInfo.CurrentCulture) + " m"));
        }
    }
}
