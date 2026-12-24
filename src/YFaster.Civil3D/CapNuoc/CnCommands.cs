using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Civil3D.ThoatNuoc;
using YFaster.Core;
using YFaster.Core.CapNuoc;
using YFaster.Core.Services;
using YFaster.Core.ThoatNuoc;
using YFaster.UI.Forms;
using YFaster.UI.Forms.CapNuoc;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.Civil3D.CapNuoc.CnCommands))]

namespace YFaster.Civil3D.CapNuoc
{
    /// <summary>Lệnh giao diện nhóm Cấp nước.</summary>
    public sealed class CnCommands
    {
        private static readonly CultureInfo Cu = CultureInfo.CurrentCulture;
        private static WaterScheduleInput? _last;
        private static System.Windows.Forms.Form? _form, _result;

        [CommandMethod("YT_CN_THONGKE")]
        [RibbonCommand(Discipline.CapNuoc, "Thống kê\ncấp nước", Glyph = "Σ", Order = 10,
            TooltipTitle = "Thống kê ống, phụ kiện, thiết bị cấp nước",
            Tooltip = "Đọc Pressure Network: ống theo DN và vật liệu, phụ kiện, van, trụ cứu hỏa, đồng hồ và khối lượng hào. Xuất Excel 4 sheet.",
            Description = "Đọc Pressure Network (NetworkNames, rỗng = mọi mạng): mỗi ống tên, nút đầu/cuối, DN, vật liệu, chiều dài 3D giữa tâm hai phụ kiện "
                + "(Use2DLength = true thì đo bằng), độ sâu chôn min/max theo mặt tham chiếu của ống; phụ kiện gộp theo loại, cỡ, góc; van, trụ cứu hỏa, đồng hồ "
                + "kèm tọa độ. Loại không nhận ra vào nhóm ChuaPhanLoai, gán bằng KindRules. Khối lượng hào theo Trench, cao độ đất lấy trên GroundSurfaceName "
                + "hoặc mặt tham chiếu của ống. Ghi .xlsx nếu có ExcelPath. Chỉ đọc bản vẽ, không kết luận độ sâu chôn đạt hay không đạt.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(WaterScheduleService))]
        public void ThongKe()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            if (TnCommands.Reuse(_form, doc!)) return;
            var data = TnCommands.RunSafe(ed, "YT_CN_THONGKE", () => ReadLists(doc!));
            if (data == null) return;

            HostInfo.ApplyThemeToUi();
            var form = new CnScheduleForm(data.Networks, data.Surfaces, data.Parts, CnKindStore.Load(), _last);
            var host = new TnHost(doc!, form);
            form.RunRequested += input =>
            {
                if (!host.EnsureActive()) { form.SetStatus("Chuyển về bản vẽ " + host.Name + " rồi bấm lại."); return; }
                _last = input;
                if (!CnKindStore.Update(form.KindKeys, form.KindRules))
                    ed.WriteMessage("\n[YFaster] Không lưu được loại phụ kiện đã gán vào " + CnKindStore.FilePath + " (tệp hỏng hoặc đang bị khóa); lần chạy này vẫn dùng loại vừa chọn.");
                var res = TnCommands.RunSafe(ed, "YT_CN_THONGKE", () => ServiceRunner.Run(new WaterScheduleService(), input));
                if (res == null) { form.SetStatus("Không chạy được, xem thông báo trên dòng lệnh."); return; }
                foreach (var n in res.Notes) ed.WriteMessage("\n[YFaster] " + n);
                ShowResult(host, res);
                // Bản vẽ có thể đã thêm phụ kiện từ lúc mở hộp thoại: nạp lại bảng loại
                var now = TnCommands.RunSafe(ed, "YT_CN_THONGKE", () => ReadLists(doc!));
                if (now != null) form.SetParts(now.Parts, CnKindStore.Load().Concat(input.KindRules).ToList());
                form.SetStatus(res.Pipes.Count + " ống, " + res.Fittings.Sum(f => f.Count) + " phụ kiện, " + res.Devices.Count + " thiết bị. Bảng kết quả đã mở.");
            };
            TnCommands.Track(ref _form, form);
        }

        private sealed class Lists
        {
            public List<string> Networks = new List<string>();
            public List<string> Surfaces = new List<string>();
            public List<CnPart> Parts = new List<CnPart>();
        }

        private static Lists ReadLists(Document doc)
        {
            using (doc.LockDocument())
            using (var tr = doc.TransactionManager.StartTransaction())
            {
                var ctx = new AcadServiceContext(doc, tr, true);
                var snap = CnReader.Read(ctx, null, null, null, false);
                var r = new Lists
                {
                    Networks = snap.Networks.OrderBy(n => n, NaturalComparer.Instance).ToList(),
                    Surfaces = CivilHelpers.SurfaceNames(ctx).OrderBy(n => n, NaturalComparer.Instance).ToList(),
                    Parts = snap.Parts,
                };
                tr.Abort();
                return r;
            }
        }

        private static void ShowResult(TnHost host, WaterScheduleResult res)
        {
            string N(double? v, string f = "N2") => v.HasValue ? v.Value.ToString(f, Cu) : string.Empty;
            bool tr = res.Trench.Compute;
            var headers = new List<string> { "Mạng", "Tên ống", "Nút đầu", "Nút cuối", "DN (mm)", "Vật liệu", "Chiều dài (m)", "Chôn min (m)", "Chôn max (m)" };
            if (tr) headers.AddRange(new[] { "V đào (m³)", "V đệm (m³)", "V ống (m³)", "V đắp trả (m³)" });
            var rows = res.Pipes.Select(p =>
            {
                var r = new List<string> { p.Network, p.Name, p.StartNode, p.EndNode, p.DiameterMm > 0 ? p.DiameterMm.ToString(Cu) : string.Empty, p.Material,
                    N(p.Length), N(p.MinCover), N(p.MaxCover) };
                if (tr) r.AddRange(new[] { N(p.CutVolume), N(p.BeddingVolume), N(p.PipeVolume), N(p.BackfillVolume) });
                return (IReadOnlyList<string>)r;
            }).ToList();
            string footer = "Tổng " + N(res.TotalLength) + " m ("
                + string.Join("; ", res.PipeSummary.Select(s => "DN" + s.DiameterMm + " " + s.Material + " " + N(s.Length) + " m")) + ")"
                + (tr && res.TrenchPipeCount > 0 ? " · Đào " + N(res.TotalCut) + " m³, đệm " + N(res.TotalBedding) + " m³, đắp trả " + N(res.TotalBackfill) + " m³" : string.Empty);
            var form = new TableResultForm("Thống kê cấp nước",
                WaterSchedule.LengthNote(res.Use2DLength) + " Nhấp đúp để phóng tới đối tượng; \"Xuất Excel...\" ghi 4 sheet.", headers, rows, footer)
            {
                ExcelWorkbookFactory = () => WaterSchedule.ToWorkbook(res),
                ExportWithProgress = true,
            };
            form.Grid.FitColumn(1);
            var rh = new TnHost(host.Document, form);
            form.Grid.RowActivated += i => { if (i >= 0 && i < res.Pipes.Count) rh.ZoomTo(res.Pipes[i].MidX, res.Pipes[i].MidY); };

            form.AddTab("Ống", "Phụ kiện", new[] { "Loại", "Cỡ", "Góc (độ)", "Số lượng", "Ghi chú" },
                res.Fittings.Select(f => (IReadOnlyList<string>)new[] { CnClassifier.KindText(f.Kind), f.Size, N(f.AngleDeg, "0.#"), f.Count.ToString(Cu), f.Note }).ToList())
                .FitColumn(0);
            var dev = form.AddTab("Ống", "Thiết bị", new[] { "Loại", "Mạng", "Tên", "Cỡ", "X (Bắc)", "Y (Đông)", "Cao độ (m)", "Ghi chú" },
                res.Devices.Select(d => (IReadOnlyList<string>)new[] { CnClassifier.KindText(d.Kind), d.Network, d.Name, d.Size, N(d.Y, "N3"), N(d.X, "N3"), N(d.Z, "0.000"), d.Note }).ToList());
            dev.FitColumn(2);
            dev.RowActivated += i => { if (i >= 0 && i < res.Devices.Count) rh.ZoomTo(res.Devices[i].X, res.Devices[i].Y); };

            var sum = WaterSchedule.SummaryRows(res)
                .Select(r => (IReadOnlyList<string>)r.Select(c => c is double v ? N(v) : Convert.ToString(c, Cu) ?? string.Empty).ToList())
                .Concat(res.Notes.Select(n => (IReadOnlyList<string>)new[] { "Ghi chú: " + n })).ToList();
            form.AddTab("Ống", "Tổng hợp", WaterSchedule.SummaryHeaders, sum).FitColumn(0);
            TnCommands.ShowResult(ref _result, form);
        }
    }
}
