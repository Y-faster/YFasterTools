using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Civil3D.KhaoSat;
using YFaster.Core;
using YFaster.Core.GiaoThong;
using YFaster.Core.Services;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using CivilDb = Autodesk.Civil.DatabaseServices;

[assembly: CommandClass(typeof(YFaster.Civil3D.GiaoThong.GiaoThongCommands))]

namespace YFaster.Civil3D.GiaoThong
{
    /// <summary>Lệnh giao diện nhóm Giao thông GĐ2: rải cọc, bảng yếu tố cong.</summary>
    public sealed class GiaoThongCommands
    {
        private static readonly CultureInfo Cu = CultureInfo.CurrentCulture;

        // Tham số lần chạy trước trong phiên làm việc (không ghi ra đĩa).
        private static StakeoutInput _lastStakeout = new StakeoutInput();

        [CommandMethod("YT_GT_COC", CommandFlags.UsePickSet)]
        [RibbonCommand(Discipline.GiaoThong, "Rải\ncọc", Glyph = "K", Order = 20,
            TooltipTitle = "Rải cọc và bảng tọa độ cọc",
            Tooltip = "Rải cọc Km, H, TĐ/NĐ/P/NC/TC, cọc chi tiết và cọc bổ sung thành Sample Line Civil 3D (chọn style từ template); bảng tọa độ + cao độ TN/TK, xuất Excel.",
            Description = "Rải cọc trên tuyến (Alignment) AlignmentName: cọc Km (bội 1000 m), H1..H9 (bội 100 m), cọc chủ yếu đường cong "
                + "TĐn/NĐn/Pn/NCn/TCn (n = số đỉnh), đầu/cuối tuyến, cọc chi tiết theo bội số DetailInterval trên đoạn thẳng và CurveInterval "
                + "trong cong (đánh số DetailPrefix + số thứ tự), cọc bổ sung ExtraStakes. Cọc trùng lý trình (≤ 5 mm) gộp, giữ tên ưu tiên "
                + "Km > H > đường cong > bổ sung > đầu/cuối > chi tiết. Bảng: STT, tên, lý trình, khoảng cách lẻ/cộng dồn, X (Bắc), Y (Đông), "
                + "cao độ tự nhiên từ mặt SurfaceName, cao độ thiết kế từ trắc dọc ProfileName, đào/đắp. CreateSampleLines = true tạo mỗi cọc "
                + "một Sample Line (tên = tên cọc, bề rộng SwathLeft/SwathRight) trong Sample Line Group SampleLineGroupName (chưa có thì tạo), "
                + "style SampleLineStyleName, nhãn nhóm mới LabelStyleName, lấy mẫu mặt SurfaceName nếu SampleSurface; ReplaceOld xóa Sample Line "
                + "do YFaster tạo trước đó trong nhóm. ExcelPath: ghi .xlsx. Chưa xét phương trình lý trình (station equation). "
                + "Ghi vào bản vẽ khi CreateSampleLines.",
            Access = CommandAccess.Write,
            Service = typeof(StakeoutService))]
        public void RaiCoc()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;

            // Tuyến, trắc dọc, mặt, nhóm Sample Line, style (từ template) để điền hộp thoại
            var choices = new StakeoutFormChoices();
            string? picked = PickedAlignmentName(ed, doc!.Database);
            using (doc.LockDocument())
            using (var tr = doc.TransactionManager.StartTransaction())
            {
                var ctx = new AcadServiceContext(doc, tr, true);
                foreach (var a in AlignmentReader.All(ctx))
                {
                    choices.Alignments.Add(a.Name);
                    choices.Profiles[a.Name] = AlignmentReader.ProfileNames(tr, a);
                    choices.Groups[a.Name] = AlignmentReader.SampleLineGroupNames(tr, a);
                }
                choices.Surfaces.AddRange(CivilHelpers.SurfaceNames(ctx));
                var civil = CivilHelpers.CivilDoc(ctx);
                choices.SampleLineStyles.AddRange(AlignmentReader.StyleNames(tr, civil.Styles.SampleLineStyles));
                choices.LabelStyles.AddRange(AlignmentReader.StyleNames(tr, civil.Styles.LabelStyles.SampleLineLabelStyles.LabelStyles));
                tr.Commit();
            }
            if (choices.Alignments.Count == 0)
            {
                ed.WriteMessage("\n[YFaster] Bản vẽ không có tuyến (Alignment) nào.");
                return;
            }

            var initial = Clone(_lastStakeout);
            if (picked != null && !string.Equals(picked, initial.AlignmentName, System.StringComparison.OrdinalIgnoreCase))
            {
                initial.AlignmentName = picked;
                initial.SampleLineGroupName = null; // nhóm của tuyến khác
            }
            HostInfo.ApplyThemeToUi();
            StakeoutInput input;
            using (var form = new StakeoutForm(choices, initial))
            {
                if (AcApp.ShowModalDialog(form) != System.Windows.Forms.DialogResult.OK || form.Result == null) return;
                input = form.Result;
            }
            _lastStakeout = Clone(input);

            var res = KhaoSatCommands.Run(ed, "YT_GT_COC", () => ServiceRunner.Run(new StakeoutService(), input));
            if (res == null || res.Stakes.Count == 0) return;

            string footer = res.Stakes.Count + " cọc · " + res.CurveCount + " đường cong · Dài " + (res.EndStation - res.StartStation).ToString("N2", Cu) + " m";
            HostInfo.ApplyThemeToUi();
            using (var form = new TableResultForm("Bảng tọa độ cọc: " + res.AlignmentName,
                       "Lý trình " + StationFormatter.Format(res.StartStation) + " – " + StationFormatter.Format(res.EndStation) + ". X hướng Bắc, Y hướng Đông.",
                       StakeTable.Headers, StakeTable.Rows(res.Stakes, Cu), footer))
            {
                form.ExcelWorkbookFactory = () => StakeTable.ToWorkbook(res);
                AcApp.ShowModalDialog(form);
            }
        }

        [CommandMethod("YT_GT_CONG", CommandFlags.UsePickSet)]
        [RibbonCommand(Discipline.GiaoThong, "Bảng yếu tố\ncong", Glyph = "R", Order = 30,
            TooltipTitle = "Bảng yếu tố đường cong nằm",
            Tooltip = "Lập bảng đỉnh Đ1, Đ2...: góc chuyển hướng α, R, chuyển tiếp, T, P, K, lý trình TĐ/P/TC/đỉnh, tọa độ đỉnh. Chọn tuyến hoặc Enter = mọi tuyến.",
            Description = "Đọc hình học tuyến (cung tròn, chuyển tiếp, đoạn thẳng), gom chuyển tiếp – cung – chuyển tiếp thành từng đỉnh và tính: "
                + "hướng rẽ, góc chuyển hướng α (độ-phút-giây), R, chiều dài chuyển tiếp đầu/cuối, tiếp tuyến T (T1/T2 nếu không đối xứng), "
                + "phân cự P, chiều dài đường cong K (kể cả chuyển tiếp), lý trình TĐ, NĐ, P, NC, TC, lý trình đỉnh (TĐ + T), tọa độ đỉnh X (Bắc) "
                + "Y (Đông). Đỉnh = giao hai tiếp tuyến tại TĐ và TC. AlignmentNames rỗng = mọi tuyến; ExcelPath ghi .xlsx mỗi tuyến một sheet. "
                + "Chỉ đọc.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(CurveTableService))]
        public void BangCong()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;

            var input = new CurveTableInput();
            string? picked = PickedAlignmentName(ed, doc!.Database);
            if (picked == null)
            {
                var o = new PromptEntityOptions("\nChọn tuyến (Enter = mọi tuyến): ") { AllowNone = true };
                o.SetRejectMessage("\nĐối tượng không phải tuyến (Alignment).");
                o.AddAllowedClass(typeof(CivilDb.Alignment), false);
                var r = ed.GetEntity(o);
                if (r.Status == PromptStatus.OK) picked = NameOf(doc.Database, r.ObjectId);
                else if (r.Status != PromptStatus.None) return;
            }
            if (picked != null) input.AlignmentNames.Add(picked);

            var res = KhaoSatCommands.Run(ed, "YT_GT_CONG", () => ServiceRunner.Run(new CurveTableService(), input));
            if (res == null) return;
            if (res.Curves.Count == 0)
            {
                ed.WriteMessage("\n[YFaster] Không có đường cong nào.");
                return;
            }

            HostInfo.ApplyThemeToUi();
            using (var form = new TableResultForm("Bảng yếu tố cong",
                       res.AlignmentCount + " tuyến. α góc chuyển hướng, T tiếp tuyến, P phân cự, K chiều dài cong (kể cả chuyển tiếp).",
                       CurveTable.Headers, CurveTable.Rows(res.Curves, Cu), res.Curves.Count + " đường cong"))
            {
                form.ExcelWorkbookFactory = () => CurveTable.ToWorkbook(res);
                AcApp.ShowModalDialog(form);
            }
        }

        // ---------- dùng chung ----------

        /// <summary>Tuyến trong tập chọn sẵn (PICKFIRST) nếu có đúng một tuyến; xóa tập chọn sẵn khi đã dùng.</summary>
        private static string? PickedAlignmentName(Editor ed, Database db)
        {
            var sel = ed.SelectImplied();
            if (sel.Status != PromptStatus.OK || sel.Value == null) return null;
            var names = sel.Value.GetObjectIds().Select(id => NameOf(db, id)).Where(n => n != null).Distinct().ToList();
            if (names.Count != 1) return null;
            ed.SetImpliedSelection(new ObjectId[0]);
            return names[0];
        }

        private static string? NameOf(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                return tr.GetObject(id, OpenMode.ForRead) is CivilDb.Alignment a ? a.Name : null;
        }

        private static StakeoutInput Clone(StakeoutInput i)
            => YFaster.Core.Json.JsonDto.Deserialize<StakeoutInput>(YFaster.Core.Json.JsonDto.Serialize(i));
    }
}
