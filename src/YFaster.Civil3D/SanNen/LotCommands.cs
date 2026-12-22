using System;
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
using YFaster.Core.SanNen;
using YFaster.Core.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using CivilDb = Autodesk.Civil.DatabaseServices;

[assembly: CommandClass(typeof(YFaster.Civil3D.SanNen.LotCommands))]

namespace YFaster.Civil3D.SanNen
{
    /// <summary>Lệnh San nền v2 (lô, lưới chung, khối lượng nhiều lô) trên dòng lệnh.</summary>
    public sealed class LotCommands
    {
        private static readonly CultureInfo Cu = CultureInfo.CurrentCulture;

        internal static SanNenSite LoadSite(Database db)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                return SiteStore.Load(tr, db);
        }

        [CommandMethod("YT_SN_LO")]
        [RibbonCommand(Discipline.SanNen, "Lô\nsan nền", Glyph = "▭", Order = 5,
            TooltipTitle = "Lô san nền",
            Tooltip = "Thêm, sửa, xóa lô: chọn polyline ranh, đặt tên, dùng mặt thiết kế chung, mặt riêng hoặc cốt san phẳng. Lô lưu trong bản vẽ.",
            Description = "Quản lý lô san nền lưu trong bản vẽ (từ điển YT_SANNEN). Action Them: thêm lô (Lot.Name duy nhất, Lot.BoundaryHandle "
                + "polyline khép kín, Lot.DesignSurfaceName = mặt thiết kế riêng hoặc bỏ trống để dùng mặt chung, Lot.DesignElevation = cốt san phẳng). "
                + "Sua: thay lô cùng tên. Xoa: xóa lô và mọi đối tượng tool đã vẽ cho lô (XData YT_SN). Trả về thiết lập đã lưu.",
            Access = CommandAccess.Write,
            Service = typeof(LotEditService))]
        public void Lo()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var db = doc!.Database;
            var site = LoadSite(db);

            string? k = Prompts.Keyword(ed, "Lô san nền (" + site.Lots.Count + " lô)", "Them",
                ("Them", "Thêm"), ("Sua", "Sửa"), ("Xoa", "Xóa"), ("DanhSach", "Danh sách"));
            if (k == null) return;
            if (k == "DanhSach")
            {
                PrintLots(ed, site);
                return;
            }

            var input = new LotEditInput();
            if (k == "Xoa")
            {
                string? name = AskLotName(ed, site);
                if (name == null) return;
                bool? ok = Prompts.YesNo(ed, "Xóa lô " + name + " và các đối tượng tool đã vẽ cho lô?", false);
                if (ok != true) return;
                input.Action = LotAction.Xoa;
                input.Lot = new SanNenLot { Name = name };
            }
            else if (k == "Sua")
            {
                string? name = AskLotName(ed, site);
                if (name == null) return;
                var old = site.FindLot(name)!;
                var lot = new SanNenLot
                {
                    Name = old.Name, BoundaryHandle = old.BoundaryHandle, DesignSurfaceName = old.DesignSurfaceName,
                    DesignElevation = old.DesignElevation, ManualMerges = old.ManualMerges.ToList(),
                    StripDepth = old.StripDepth, MuckDepth = old.MuckDepth,
                };
                bool? reb = Prompts.YesNo(ed, "Chọn lại ranh lô?", false);
                if (reb == null) return;
                if (reb.Value)
                {
                    var b = Prompts.PickBoundary(ed, "Chọn ranh lô (polyline khép kín): ");
                    if (b.IsNull) return;
                    lot.BoundaryHandle = b.Handle.ToString();
                }
                if (!AskLotDesign(ed, db, site, lot)) return;
                string? merges = Prompts.Text(ed, "Ghép ô thủ công (vd H3:C12>H3:C11; cách nhau dấu ;, \"-\" = bỏ hết)", string.Join(";", lot.ManualMerges));
                if (merges == null) return;
                lot.ManualMerges = merges.Trim() == "-" ? new List<string>()
                    : merges.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                if (!AskDepth(ed, "Bóc hữu cơ riêng của lô (m; \"-\" = theo chung " + Fmt(site.StripDepth) + ")", lot.StripDepth, out var sd)) return;
                if (!AskDepth(ed, "Vét bùn riêng của lô (m; \"-\" = theo chung " + Fmt(site.MuckDepth) + ")", lot.MuckDepth, out var md)) return;
                lot.StripDepth = sd;
                lot.MuckDepth = md;
                input.Action = LotAction.Sua;
                input.Lot = lot;
            }
            else
            {
                var b = Prompts.PickBoundary(ed, "Chọn ranh lô (polyline khép kín): ");
                if (b.IsNull) return;
                string def = "LO" + (site.Lots.Count + 1).ToString(CultureInfo.InvariantCulture);
                while (site.FindLot(def) != null) def += "_";
                string? name = Prompts.Text(ed, "Tên lô", def);
                if (name == null) return;
                var lot = new SanNenLot { Name = name, BoundaryHandle = b.Handle.ToString() };
                if (!AskLotDesign(ed, db, site, lot)) return;
                input.Action = LotAction.Them;
                input.Lot = lot;
            }

            var res = KhaoSatCommands.Run(ed, "YT_SN_LO", () => ServiceRunner.Run(new LotEditService(), input));
            if (res != null && input.Action == LotAction.Them && res.Lots.Count == 1)
                ed.WriteMessage("\n[YFaster] Tiếp theo: YT_SN_LUOI để chọn mặt tự nhiên, mặt thiết kế chung và lưới.");
        }

        [CommandMethod("YT_SN_LUOI")]
        [RibbonCommand(Discipline.SanNen, "Lưới\nsan nền", Glyph = "#", Order = 6,
            TooltipTitle = "Lưới san nền chung",
            Tooltip = "Chọn mặt tự nhiên, mặt thiết kế chung, cạnh ô, góc xoay (tự động theo lô, nhập tay hoặc theo 2 điểm), gốc lưới. Vẽ lưới cắt theo ranh lô.",
            Description = "Thiết lập lưới chung cho mọi lô và lưu trong bản vẽ: ExistingSurfaceName, DesignSurfaceName (mặt chung), CellSize, "
                + "AngleMode TuDong (góc hình chữ nhật bao nhỏ nhất của các lô) hoặc NhapTay (GridAngleDeg, độ ngược chiều kim đồng hồ từ trục x), "
                + "BaseX/BaseY (bỏ trống = góc dưới trái hình bao theo hướng lưới), MergeBelowPercent. Trường bỏ trống giữ giá trị đã lưu. "
                + "DrawGrid: xóa lưới cũ của tool và vẽ đường lưới cắt theo ranh từng lô (layer YT_SN_LUOI). Tên ô H<hàng>:C<cột> theo lưới chung.",
            Access = CommandAccess.Write,
            Service = typeof(GridSetupService))]
        public void Luoi()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var db = doc!.Database;
            var site = LoadSite(db);
            if (site.Lots.Count == 0)
            {
                ed.WriteMessage("\n[YFaster] Chưa có lô nào. Chạy YT_SN_LO trước.");
                return;
            }
            var input = new GridSetupInput();

            if (!AskSurface(ed, db, "tự nhiên", site.ExistingSurfaceName, out string? eg)) return;
            input.ExistingSurfaceName = eg;
            if (!AskSurface(ed, db, "thiết kế chung", site.DesignSurfaceName, out string? fg)) return;
            input.DesignSurfaceName = fg;

            double? cell = Prompts.Double(ed, "Cạnh ô lưới, m", site.CellSize, false, out bool cancel);
            if (cancel || !cell.HasValue) return;
            input.CellSize = cell.Value;

            string? a = Prompts.Keyword(ed, "Góc xoay lưới (hiện " + site.GridAngleDeg.ToString("0.###", Cu) + "°)", "TuDong",
                ("TuDong", "Tự động theo lô"), ("NhapTay", "Nhập góc"), ("TheoCanh", "Theo 2 điểm"));
            if (a == null) return;
            if (a == "TuDong")
            {
                input.AngleMode = GridAngleMode.TuDong;
            }
            else if (a == "NhapTay")
            {
                double? deg = Prompts.Double(ed, "Góc xoay, độ (ngược chiều kim đồng hồ từ trục X)", site.GridAngleDeg, false, out cancel);
                if (cancel || !deg.HasValue) return;
                input.AngleMode = GridAngleMode.NhapTay;
                input.GridAngleDeg = deg.Value;
            }
            else
            {
                var p1 = ed.GetPoint("\nĐiểm đầu cạnh (hướng trục cột lưới): ");
                if (p1.Status != PromptStatus.OK) return;
                var o2 = new PromptPointOptions("\nĐiểm cuối cạnh: ") { UseBasePoint = true, BasePoint = p1.Value };
                var p2 = ed.GetPoint(o2);
                if (p2.Status != PromptStatus.OK) return;
                var w1 = p1.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                var w2 = p2.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                input.AngleMode = GridAngleMode.NhapTay;
                input.GridAngleDeg = Math.Atan2(w2.Y - w1.Y, w2.X - w1.X) * 180.0 / Math.PI;
            }

            string? b = Prompts.Keyword(ed, "Gốc lưới", "TuDong", ("TuDong", "Góc hình bao"), ("ChonDiem", "Chọn điểm"));
            if (b == null) return;
            if (b == "ChonDiem")
            {
                var p = ed.GetPoint("\nGốc lưới (một nút lưới nằm tại đây): ");
                if (p.Status != PromptStatus.OK) return;
                var w = p.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                input.BaseX = w.X;
                input.BaseY = w.Y;
            }

            double? merge = Prompts.Double(ed, "Tự ghép ô lẻ nhỏ hơn (% ô đầy), 0 = không", site.MergeBelowPercent ?? 0, false, out cancel);
            if (cancel || !merge.HasValue) return;
            input.MergeBelowPercent = merge.Value;

            var res = KhaoSatCommands.Run(ed, "YT_SN_LUOI", () => ServiceRunner.Run(new GridSetupService(), input));
            if (res != null) ed.WriteMessage("\n[YFaster] Tiếp theo: YT_SN_KHOILUONG để tính khối lượng và vẽ block ô, block nút.");
        }

        [CommandMethod("YT_SN_KHOILUONG")]
        [RibbonCommand(Discipline.SanNen, "Khối lượng\nnhiều lô", Glyph = "▦", Order = 10,
            TooltipTitle = "Khối lượng san nền nhiều lô",
            Tooltip = "Chọn lô (hoặc tất cả), cách tính, số làm tròn, xóa kết quả cũ. Vẽ block ô (khối lượng ròng, đào đỏ, đắp vàng), block nút; bảng tổng hợp, Excel, chèn bảng CAD.",
            Description = "Tính khối lượng đào đắp các lô đã lưu (YT_SN_LO) trên lưới chung có thể xoay (YT_SN_LUOI). Mỗi lô dùng mặt thiết kế riêng, "
                + "cốt san phẳng, hoặc mặt chung. LotNames rỗng = mọi lô. Method mặc định TamGiac; Decimals làm tròn diện tích, khối lượng. "
                + "DeleteOld: xóa block ô, block nút, viền ô ghép (và lưới nếu DrawGrid) mà tool đã vẽ cho các lô này rồi vẽ lại. "
                + "Block YT_SN_O: TenO, DienTich, KhoiLuong (ròng = đắp − đào, màu đỏ khi đào, vàng khi đắp), Caodotrungbinh. Block YT_SN_NUT: "
                + "CDTN, CDTK, ChenhCao tại nút lưới trong lô. ExcelPath: sheet TONG HOP, THEO COT và mỗi lô một sheet chi tiết theo mẫu. "
                + "InsertTables: chèn bảng tổng hợp theo lô và bảng khối lượng theo cột lưới tại TableX, TableY. "
                + "StripDepth/MuckDepth (m, người dùng nhập; lô có thể ghi đè): hạ mặt TN một lớp trước khi tính đào đắp, khối lượng bóc/vét = "
                + "diện tích đã tính × độ dày (thêm cột trong bảng tổng hợp). CrossCheck: so đào/đắp từng lô với TIN Volume Surface tạm "
                + "của Civil 3D trong ranh lô, báo % chênh, thêm sheet KIEM TRA C3D. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(MultiLotVolumeService))]
        public void KhoiLuong()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var site = LoadSite(doc!.Database);
            if (site.Lots.Count == 0)
            {
                ed.WriteMessage("\n[YFaster] Chưa có lô nào. Chạy YT_SN_LO, rồi YT_SN_LUOI. Cần tính nhanh một ranh: YT_SN_KLNHANH.");
                return;
            }
            var input = new MultiLotInput();
            string? sel = Prompts.Keyword(ed, "Lô cần tính (" + string.Join(", ", site.Lots.Select(l => l.Name)) + ")", "TatCa", ("TatCa", "Tất cả"), ("Chon", "Chọn tên"));
            if (sel == null) return;
            if (sel == "Chon")
            {
                string? names = Prompts.Text(ed, "Tên lô, cách nhau dấu phẩy", site.Lots[0].Name);
                if (names == null) return;
                input.LotNames = names.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            }
            string? m = Prompts.Keyword(ed, "Cách tính", site.Method.ToString(), ("TamGiac", "Tam giác"), ("DaGiac", "Đa giác"), ("OVuong", "Ô vuông"));
            if (m == null) return;
            input.Method = (GridVolumeMethod)Enum.Parse(typeof(GridVolumeMethod), m);
            double? dec = Prompts.Double(ed, "Số chữ số thập phân (diện tích, khối lượng)", site.Decimals, false, out bool cancel);
            if (cancel || !dec.HasValue) return;
            input.Decimals = Math.Max(0, Math.Min(6, (int)Math.Round(dec.Value)));
            bool? del = Prompts.YesNo(ed, "Xóa kết quả cũ của các lô này trước khi vẽ?", true);
            if (del == null) return;
            input.DeleteOld = del.Value;
            double? strip = Prompts.Double(ed, "Độ dày bóc hữu cơ chung (m, 0 = không bóc)", site.StripDepth, false, out bool c1);
            if (c1 || !strip.HasValue) return;
            double? muck = Prompts.Double(ed, "Độ dày vét bùn chung (m, 0 = không vét)", site.MuckDepth, false, out bool c2);
            if (c2 || !muck.HasValue) return;
            input.StripDepth = strip.Value;
            input.MuckDepth = muck.Value;
            bool? cc = Prompts.YesNo(ed, "So với Volume Surface của Civil 3D (kiểm tra chéo)?", false);
            if (cc == null) return;
            input.CrossCheck = cc.Value;

            var res = KhaoSatCommands.Run(ed, "YT_SN_KHOILUONG", () => ServiceRunner.Run(new MultiLotVolumeService(), input));
            if (res == null) return;
            ShowSummary(res);
        }

        [CommandMethod("YT_SN_TINHLAI")]
        [RibbonCommand(Discipline.SanNen, "Tính lại", Glyph = "↻", Order = 11, Large = false,
            TooltipTitle = "Tính lại khối lượng các lô",
            Tooltip = "Khi mặt tự nhiên hoặc mặt thiết kế thay đổi: tính lại các lô đã tính bằng thiết lập đã lưu, xóa và vẽ lại block.",
            Description = "Tính lại khối lượng các lô (LotNames rỗng = mọi lô đã tính ít nhất một lần) bằng thiết lập lưu trong bản vẽ; "
                + "xóa kết quả cũ và vẽ lại lưới, block ô, block nút. Dùng khi mặt TN/TK đã sửa. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(RecomputeService))]
        public void TinhLai()
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            if (ed == null) return;
            var res = KhaoSatCommands.Run(ed, "YT_SN_TINHLAI", () => ServiceRunner.Run(new RecomputeService(), new RecomputeInput()));
            if (res != null) ShowSummary(res);
        }

        private static string Fmt(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>Độ dày riêng của lô: số ≥ 0, "-" = theo thiết lập chung (null). Esc → false.</summary>
        private static bool AskDepth(Editor ed, string message, double? current, out double? value)
        {
            value = current;
            while (true)
            {
                string? s = Prompts.Text(ed, message, current.HasValue ? Fmt(current.Value) : "-");
                if (s == null) return false;
                s = s.Trim();
                if (s == "-") { value = null; return true; }
                if (double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v >= 0) { value = v; return true; }
                ed.WriteMessage("\n[YFaster] Nhập số ≥ 0 hoặc \"-\".");
            }
        }

        /// <summary>Bảng tổng hợp theo lô: Excel nhiều sheet, chèn bảng CAD; sau đó hỏi chèn thêm bảng theo cột lưới.</summary>
        internal static void ShowSummary(MultiLotResult res)
        {
            var t = MultiLotCalculator.LotSummaryTable(res);
            string method = res.Method == GridVolumeMethod.OVuong ? "ô vuông" : res.Method == GridVolumeMethod.TamGiac ? "chia tam giác" : "đa giác";
            HostInfo.ApplyThemeToUi();
            TableResultFormHolder.Show(t,
                res.Lots.Count + " lô, lưới " + res.CellSize.ToString("0.##", Cu) + " m, góc " + res.GridAngleDeg.ToString("0.###", Cu) + "°, " + method + ".",
                "Đắp " + res.TotalFill.ToString("N2", Cu) + " m³ · Đào " + res.TotalCut.ToString("N2", Cu) + " m³ · Đắp − đào " + res.Balance.ToString("N2", Cu) + " m³",
                () => MultiLotCalculator.ToWorkbook(res),
                0.125 * res.CellSize,
                () => MultiLotCalculator.ColumnTable(res));
        }

        private static void PrintLots(Editor ed, SanNenSite site)
        {
            if (site.Lots.Count == 0) { ed.WriteMessage("\n[YFaster] Chưa có lô nào."); return; }
            ed.WriteMessage("\n[YFaster] Mặt TN: " + Or(site.ExistingSurfaceName) + " · mặt TK chung: " + Or(site.DesignSurfaceName)
                            + " · lưới " + site.CellSize.ToString("0.##", Cu) + " m, góc " + site.GridAngleDeg.ToString("0.###", Cu) + "°");
            foreach (var l in site.Lots)
            {
                string design = l.DesignElevation.HasValue ? "cốt san " + l.DesignElevation.Value.ToString("0.00", Cu) : l.DesignSurfaceName ?? "mặt chung";
                string st = l.LastResult == null ? "chưa tính"
                    : "đắp " + l.LastResult.Fill.ToString("N2", Cu) + " m³, đào " + l.LastResult.Cut.ToString("N2", Cu) + " m³";
                ed.WriteMessage("\n  " + l.Name + ": " + design + "; " + st + (l.ManualMerges.Count > 0 ? "; ghép " + string.Join(";", l.ManualMerges) : string.Empty));
            }
        }

        private static string Or(string? s) => string.IsNullOrWhiteSpace(s) ? "(chưa chọn)" : s!;

        private static string? AskLotName(Editor ed, SanNenSite site)
        {
            if (site.Lots.Count == 0) { ed.WriteMessage("\n[YFaster] Chưa có lô nào."); return null; }
            string? name = Prompts.Text(ed, "Tên lô (" + string.Join(", ", site.Lots.Select(l => l.Name)) + ")", site.Lots[0].Name);
            if (name == null) return null;
            if (site.FindLot(name) == null) { ed.WriteMessage("\n[YFaster] Không có lô \"" + name + "\"."); return null; }
            return site.FindLot(name)!.Name;
        }

        /// <summary>Mặt thiết kế của lô: chung (mặc định), mặt riêng chọn trên bản vẽ, hoặc cốt san phẳng.</summary>
        private static bool AskLotDesign(Editor ed, Database db, SanNenSite site, SanNenLot lot)
        {
            string cur = lot.DesignElevation.HasValue ? "CotSan" : string.IsNullOrWhiteSpace(lot.DesignSurfaceName) ? "Chung" : "MatRieng";
            string? k = Prompts.Keyword(ed, "Mặt thiết kế của lô (chung: " + Or(site.DesignSurfaceName) + ")", cur,
                ("Chung", "Mặt chung"), ("MatRieng", "Mặt riêng"), ("CotSan", "Cốt san phẳng"));
            if (k == null) return false;
            lot.DesignSurfaceName = null;
            lot.DesignElevation = null;
            if (k == "MatRieng")
            {
                var id = Prompts.PickSurface(ed, "Chọn mặt thiết kế riêng của lô: ");
                if (id.IsNull) return false;
                lot.DesignSurfaceName = SurfaceName(db, id);
            }
            else if (k == "CotSan")
            {
                double? z = Prompts.Double(ed, "Cốt san phẳng, m", null, false, out bool c);
                if (c || !z.HasValue) return false;
                lot.DesignElevation = z.Value;
            }
            return true;
        }

        /// <summary>Đã có mặt → hỏi giữ hay chọn lại; chưa có → bắt buộc chọn. name = null nghĩa là giữ nguyên.</summary>
        private static bool AskSurface(Editor ed, Database db, string what, string current, out string? name)
        {
            name = null;
            if (!string.IsNullOrWhiteSpace(current))
            {
                bool? change = Prompts.YesNo(ed, "Mặt " + what + " hiện tại: " + current + ". Chọn mặt khác?", false);
                if (change == null) return false;
                if (!change.Value) return true;
            }
            var id = Prompts.PickSurface(ed, "Chọn mặt " + what + ": ");
            if (id.IsNull) return false;
            name = SurfaceName(db, id);
            return true;
        }

        private static string SurfaceName(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                return ((CivilDb.Surface)tr.GetObject(id, OpenMode.ForRead)).Name;
        }
    }

    /// <summary>Hiện bảng tổng hợp; nút Chèn bảng vào CAD, sau đó hỏi chèn thêm bảng thứ hai.</summary>
    internal static class TableResultFormHolder
    {
        public static void Show(YFaster.Core.Export.TableData t, string subtitle, string footer, Func<YFaster.Core.Export.XlsxWorkbook> excel,
                                double textHeight, Func<YFaster.Core.Export.TableData>? second)
        {
            using (var form = ResultDialogs.FromTable(t, subtitle, footer))
            {
                form.ExcelWorkbookFactory = excel;
                form.AllowCadInsert = true;
                AcApp.ShowModalDialog(form);
                if (form.CadTableToInsert == null) return;
                if (!CadTableWriter.PromptAndInsert(form.CadTableToInsert, textHeight, SanNenDraw.LayerTable)) return;
            }
            if (second == null) return;
            var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            if (ed == null) return;
            var t2 = second();
            bool? more = Prompts.YesNo(ed, "Chèn thêm \"" + t2.Title + "\"?", true);
            if (more == true) CadTableWriter.PromptAndInsert(t2, textHeight, SanNenDraw.LayerTable);
        }
    }
}
