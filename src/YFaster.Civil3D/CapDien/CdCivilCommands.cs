using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.CapDien;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.GiaoThong;
using YFaster.Core;
using YFaster.Core.CapDien;
using YFaster.Core.Services;
using YFaster.Core.ThoatNuoc;
using YFaster.UI.Forms;
using YFaster.UI.Forms.CapDien;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using CivilDb = Autodesk.Civil.DatabaseServices;

[assembly: CommandClass(typeof(YFaster.Civil3D.CapDien.CdCivilCommands))]

namespace YFaster.Civil3D.CapDien
{
    /// <summary>YT_CD_COT: cần Alignment nên chỉ có trong Civil 3D.</summary>
    public sealed class CdCivilCommands
    {
        private static PoleLayoutInput? _last;
        private static System.Windows.Forms.Form? _form, _result;

        [CommandMethod("YT_CD_COT")]
        [RibbonCommand(Discipline.CapDien, "Rải cột\ntheo tuyến", Glyph = "⌖", Order = 10,
            TooltipTitle = "Rải cột điện, cột đèn theo tuyến",
            Tooltip = "Rải block cột theo Alignment với bước cột đo dọc hàng cột, ngắt tại nút giao, đánh số riêng trái, phải. Thêm cột tay và cập nhật khi tuyến thay đổi.",
            Description = "Action = RaiCot: rải block cột (BlockName, rỗng = block mặc định) trên Alignments theo Arrangement, Offset, Spacing (đo dọc hàng cột), CurveSpacing, Mode "
                + "(CoDinh báo đoạn lẻ, ChiaDeu không vượt bước), ngắt tại nút giao với JunctionGap mỗi phía. ThemCot: thêm cột tại Points. CapNhat: đưa cột về đúng lý trình, "
                + "khoảng cách sau khi tuyến thay đổi; cột dời tay xử lý theo MovedPoles. Tên theo NamePattern, đánh số riêng từng hàng. Trả tọa độ X (Bắc), Y (Đông), khoảng cách tới "
                + "cột trước, đoạn rải. Không tính chiếu sáng, không kết luận bước cột đạt chuẩn. DryRun = xem trước. Hoàn tác bằng một lần U.",
            Access = CommandAccess.Write,
            Service = typeof(PoleLayoutService))]
        public void RaiCot()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null || CdHost.Reuse(_form, doc)) return;
            var ed = doc.Editor;
            var data = CdHost.RunSafe(ed, "YT_CD_COT", () => CdCommands.ReadOnly(doc, Read));
            if (data == null) return;
            if (data.Routes.Count == 0) { ed.WriteMessage("\n[YFaster] Bản vẽ chưa có tuyến (Alignment) nào."); return; }

            HostInfo.ApplyThemeToUi();
            var form = new CdPoleForm(data.Routes, data.Blocks, _last ?? new PoleLayoutInput());
            var host = new CdHost(doc, form);
            form.DevicesRequested += () => { if (host.EnsureActive()) CdCommands.OpenDevices(); };
            bool picking = false;
            form.PickRoutesRequested += () =>
            {
                form.SetStatus("Chọn các tuyến trên mặt bằng, nhấn Enter để kết thúc.");
                if (picking) return; // bấm lại khi bản vẽ đang chờ chọn
                picking = true;
                host.InCommandContext(() => CdHost.RunSafe(ed, "YT_CD_COT", () => PickRoutes(doc)), r =>
                {
                    picking = false;
                    Picked(doc, form, r);
                });
            };
            form.RunRequested += (input, preview) =>
            {
                _last = input;
                host.InCommandContext(() => CdHost.RunSafe(ed, "YT_CD_COT", () => ServiceRunner.Run(new PoleLayoutService(), input, preview)),
                                      res => Done(doc, form, res, preview, input.Action));
            };
            form.AddRequested += input =>
            {
                form.SetStatus("Chỉ các điểm đặt cột trên bản vẽ, nhấn Enter để kết thúc.");
                host.InCommandContext(() =>
                {
                    input.Points = PickPoints(ed);
                    return input.Points.Count == 0 ? null : CdHost.RunSafe(ed, "YT_CD_COT", () => ServiceRunner.Run(new PoleLayoutService(), input));
                }, res => Done(doc, form, res, false, input.Action));
            };
            CdHost.Track(ref _form, form);
        }

        private static void Picked(Document doc, CdPoleForm form, RoutePick? pick)
        {
            if (pick == null || form.IsDisposed) { form.SetStatus("Chưa chọn được tuyến nào."); return; }
            // Đọc lại danh sách: tuyến có thể vừa được tạo sau khi mở hộp thoại
            var now = pick.Names.Count == 0 ? null : CdHost.RunSafe(doc.Editor, "YT_CD_COT", () => CdCommands.ReadOnly(doc, Read));
            if (now != null) form.SetRoutes(now.Routes);
            int n = form.CheckRoutes(pick.Names);
            form.SetStatus((n == 0 ? "Không có tuyến tim (Centerline, Rail) nào trong các đối tượng đã chọn." : "Đã tích " + n + " tuyến chọn trên mặt bằng.")
                           + (pick.Skipped > 0 ? " Bỏ qua " + pick.Skipped + " tuyến mép đường, bó vỉa hoặc loại khác; tích tay trong bảng nếu cần." : string.Empty));
            form.Activate();
        }

        private sealed class RoutePick
        {
            public List<string> Names = new List<string>();
            /// <summary>Số Alignment không phải tim tuyến (mép đường, bó vỉa, tuyến ống...).</summary>
            public int Skipped;
        }

        /// <summary>Các tuyến tim người dùng chọn; null khi hủy. Quét vùng thường dính cả tuyến mép đường nên chỉ lấy tuyến tim.</summary>
        private static RoutePick? PickRoutes(Document doc)
        {
            Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView();
            var r = doc.Editor.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nChọn các tuyến (Alignment), Enter để xong: " });
            if (r.Status != PromptStatus.OK || r.Value == null) return null;
            using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                var als = r.Value.GetObjectIds().Select(id => tr.GetObject(id, OpenMode.ForRead)).OfType<CivilDb.Alignment>().ToList();
                var names = als.Where(CdRouteLocator.IsRoute).Select(a => a.Name).ToList();
                return new RoutePick { Names = names, Skipped = als.Count - names.Count };
            }
        }

        private static void Done(Document doc, CdPoleForm form, PoleLayoutResult? res, bool preview, PoleAction action)
        {
            if (res == null)
            {
                form.SetStatus(action == PoleAction.ThemCot ? "Chưa thêm cột nào." : "Không chạy được, xem thông báo trên dòng lệnh.");
                return;
            }
            ShowResult(doc, res, preview);
            if (!preview)
            {
                var now = CdHost.RunSafe(doc.Editor, "YT_CD_COT", () => CdCommands.ReadOnly(doc, Read));
                if (now != null) form.SetRoutes(now.Routes);
            }
            form.SetStatus((preview ? "Xem trước, chưa ghi bản vẽ: " : string.Empty) + res.Created + " cột mới, xóa " + res.Erased + ", cập nhật " + res.Updated
                           + (res.KeptMoved > 0 ? ", giữ " + res.KeptMoved + " cột đã dời tay" : string.Empty) + "." + (preview ? string.Empty : " U để hoàn tác."));
        }

        private sealed class Lists
        {
            public List<PoleRoute> Routes = new List<PoleRoute>();
            public List<string> Blocks = new List<string>();
        }

        private static Lists Read(AcadServiceContext ctx)
        {
            var count = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var id in CdReader.Ids(ctx, null))
            {
                if (id.ObjectClass.DxfName != "INSERT") continue;
                var tag = CdXData.ReadPole(ctx.Transaction.GetObject(id, OpenMode.ForRead));
                if (tag == null) continue;
                count.TryGetValue(tag.AlignmentHandle, out int n);
                count[tag.AlignmentHandle] = n + 1;
            }
            var r = new Lists();
            // Tuyến bó vỉa (Curb Return) chỉ dài vài mét, không rải cột theo nó
            foreach (var al in AlignmentReader.All(ctx).Where(a => a.AlignmentType != CivilDb.AlignmentType.CurbReturn))
            {
                count.TryGetValue(al.Handle.ToString(), out int n);
                r.Routes.Add(new PoleRoute { Name = al.Name, StartStation = al.StartingStation, EndStation = al.EndingStation, PoleCount = n });
            }
            r.Routes = r.Routes.OrderBy(x => x.Name, NaturalComparer.Instance).ToList();
            foreach (ObjectId id in (BlockTable)ctx.Transaction.GetObject(ctx.Database.BlockTableId, OpenMode.ForRead))
            {
                var b = (BlockTableRecord)ctx.Transaction.GetObject(id, OpenMode.ForRead);
                if (!b.IsLayout && !b.IsAnonymous && !b.IsFromExternalReference && !b.IsDependent && b.Name != PoleBlock.DefaultName) r.Blocks.Add(b.Name);
            }
            r.Blocks.Sort(NaturalComparer.Instance);
            return r;
        }

        /// <summary>Hỏi các điểm (UCS → WCS) tới khi nhấn Enter; Esc hủy hết.</summary>
        private static List<PolePoint> PickPoints(Editor ed)
        {
            Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView();
            var list = new List<PolePoint>();
            Point3d? prev = null;
            while (true)
            {
                var opt = new PromptPointOptions("\nVị trí cột " + (list.Count + 1) + " (Enter để kết thúc): ") { AllowNone = true };
                if (prev.HasValue) { opt.BasePoint = prev.Value; opt.UseBasePoint = true; opt.UseDashedLine = true; }
                var r = ed.GetPoint(opt);
                if (r.Status == PromptStatus.Cancel) return new List<PolePoint>();
                if (r.Status != PromptStatus.OK) return list;
                prev = r.Value;
                var w = r.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                list.Add(new PolePoint { Easting = w.X, Northing = w.Y });
            }
        }

        private static void ShowResult(Document doc, PoleLayoutResult res, bool preview)
        {
            var cu = CultureInfo.CurrentCulture;
            string footer = res.Poles.Count + " cột (" + string.Join(", ", res.Poles.GroupBy(p => p.Side).OrderBy(g => g.Key).Select(g => PolePlanner.SideText(g.Key).ToLower(cu) + " " + g.Count())) + ")"
                            + (res.Notes.Count > 0 ? " · " + string.Join(" ", res.Notes) : string.Empty);
            var form = new TableResultForm(preview ? "Xem trước tọa độ cột (chưa ghi bản vẽ)" : "Bảng tọa độ cột", PoleTable.DistanceNote + " Nhấp đúp để phóng tới cột.",
                                           PoleTable.Headers, PoleTable.Rows(res, cu), footer)
            {
                ExcelWorkbookFactory = () => PoleTable.ToWorkbook(res),
            };
            form.Grid.FitColumn(2);
            var rh = new CdHost(doc, form);
            form.Grid.RowActivated += i => { if (i >= 0 && i < res.Poles.Count) rh.ZoomTo(res.Poles[i].Easting, res.Poles[i].Northing); };
            if (res.Intervals.Count > 0) form.AddTab("Cột", "Đoạn rải", PoleTable.IntervalHeaders, PoleTable.IntervalRows(res, cu)).FitColumn(0);
            CdHost.ShowResult(ref _result, form);
        }
    }
}
