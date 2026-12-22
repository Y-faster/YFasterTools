using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Civil3D.KhaoSat;
using YFaster.Core;
using YFaster.Core.SanNen;
using YFaster.Core.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.Civil3D.SanNen.LotCommandsC))]

namespace YFaster.Civil3D.SanNen
{
    /// <summary>Lệnh San nền v2 đợt C: cân bằng đào đắp, tô màu ô, biên mặt thiết kế.</summary>
    public sealed class LotCommandsC
    {
        private static readonly CultureInfo Iv = CultureInfo.InvariantCulture;

        [CommandMethod("YT_SN_CANBANG")]
        [RibbonCommand(Discipline.SanNen, "Cân bằng\nđào đắp", Glyph = "⚖", Order = 17, Large = false,
            TooltipTitle = "Cân bằng đào đắp",
            Tooltip = "Tìm cốt san phẳng (hoặc độ nâng/hạ đều mặt TK) để đất đào dùng lại vừa đủ đắp. Hệ số dùng lại, hệ số đầm nén do người dùng nhập.",
            Description = "Tìm giá trị x sao cho V đắp(x) × CompactionFactor = V đào(x) × ReuseFactor bằng cách chia đôi khoảng, tính lại khối lượng "
                + "trên lưới chung mỗi lần (cùng cách tính, ghép ô, bóc hữu cơ như YT_SN_KHOILUONG). Mode CotSanPhang: x là cốt san phẳng của lô; "
                + "NangMatTK: x là độ nâng (+)/hạ (−) đều mặt thiết kế hiện có. Joint = true: một giá trị chung cho mọi lô đã chọn; false: từng lô. "
                + "Hệ số mặc định 1, người dùng nhập theo hồ sơ. Apply (chỉ CotSanPhang): lưu cốt tìm được làm cốt san phẳng của lô. Không vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(BalanceService))]
        public void CanBang()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var site = LotCommands.LoadSite(doc!.Database);
            var lots = LotCommandsB.AskLots(ed, site, "Lô cần cân bằng");
            if (lots == null) return;
            var input = new BalanceInput { LotNames = lots };
            string? m = Prompts.Keyword(ed, "Tìm", "CotSan", ("CotSan", "CotSan"), ("NangMat", "NangMat"));
            if (m == null) return;
            input.Mode = m == "CotSan" ? BalanceMode.CotSanPhang : BalanceMode.NangMatTK;
            int count = lots.Count == 0 ? site.Lots.Count : lots.Count;
            if (count > 1)
            {
                string? j = Prompts.Keyword(ed, "Cân bằng", "TungLo", ("TungLo", "TungLo"), ("Chung", "Chung"));
                if (j == null) return;
                input.Joint = j == "Chung";
            }
            double? r = Prompts.Double(ed, "Hệ số dùng lại đất đào (đất dùng được = V đào × hệ số)", 1.0, false, out bool c1);
            if (c1 || !r.HasValue) return;
            double? k = Prompts.Double(ed, "Hệ số đầm nén (đất cần = V đắp × hệ số)", 1.0, false, out bool c2);
            if (c2 || !k.HasValue) return;
            input.ReuseFactor = r.Value;
            input.CompactionFactor = k.Value;
            var res = KhaoSatCommands.Run(ed, "YT_SN_CANBANG", () => ServiceRunner.Run(new BalanceService(), input));
            if (res == null || res.Lots.Count == 0 || input.Mode != BalanceMode.CotSanPhang || !res.Lots.Any(x => x.Converged)) return;
            bool? ap = Prompts.YesNo(ed, "Lưu cốt san phẳng vừa tìm làm cốt thiết kế của lô?", false);
            if (ap != true) return;
            var save = new BalanceInput();
            foreach (var b in res.Lots.Where(x => x.Converged))
                foreach (var name in b.LotNames) save.ApplyElevations[name] = b.Value;
            KhaoSatCommands.Run(ed, "YT_SN_CANBANG", () => ServiceRunner.Run(new BalanceService(), save));
        }

        [CommandMethod("YT_SN_TOMAU")]
        [RibbonCommand(Discipline.SanNen, "Tô màu ô", Glyph = "▦", Order = 18, Large = false,
            TooltipTitle = "Tô màu ô theo chiều cao đào đắp",
            Tooltip = "Hatch ô theo chiều cao đào đắp trung bình (đào đỏ, đắp xanh, đậm dần theo độ sâu) kèm chú giải, để soát nhanh.",
            Description = "Tính khối lượng các lô (không vẽ block) rồi hatch SOLID từng ô theo chiều cao TB = khối lượng ròng / diện tích ô: đào sắc đỏ, "
                + "đắp sắc xanh dương, Classes cấp mỗi phía (1..5), bước Step (m, bỏ trống = bước tròn tự chọn). Layer YT_SN_TOMAU, trong suốt "
                + "Transparency %, nằm dưới cùng. Legend: chú giải bên phải khu. Vẽ lại thì xóa hatch cũ của các lô. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(ColorMapService))]
        public void ToMau()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var site = LotCommands.LoadSite(doc!.Database);
            var lots = LotCommandsB.AskLots(ed, site, "Lô cần tô màu");
            if (lots == null) return;
            double? st = Prompts.Double(ed, "Bước phân cấp (m, 0 = tự chọn)", 0, false, out bool c1);
            if (c1 || !st.HasValue) return;
            var input = new ColorMapInput { LotNames = lots, Step = st.Value > 0 ? st.Value : (double?)null };
            var res = KhaoSatCommands.Run(ed, "YT_SN_TOMAU", () => ServiceRunner.Run(new ColorMapService(), input));
            if (res == null) return;
            foreach (var c in res.Classes.Where(c => c.Count > 0)) ed.WriteMessage("\n  " + c.Label + ": " + c.Count + " ô (màu " + c.Color + ")");
        }

        [CommandMethod("YT_SN_BIENMAT")]
        [RibbonCommand(Discipline.SanNen, "Biên mặt\nthiết kế", Glyph = "⬡", Order = 19, Large = false,
            TooltipTitle = "Biên mặt thiết kế",
            Tooltip = "Vẽ biên ngoài của mặt (mặc định mặt TK chung) thành polyline 2D; có thể tạo lô theo biên này để chỉ tính phần có mặt thiết kế.",
            Description = "Lấy biên ngoài mặt SurfaceName (bỏ trống = mặt thiết kế chung) bằng ExtractBorder của Civil 3D, vẽ polyline 2D khép kín "
                + "trên layer YT_SN_BIENMAT (lớn nhất trước). LotName: tạo lô mới với ranh là biên lớn nhất (mặt riêng = mặt này nếu khác mặt chung). Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(SurfaceBorderService))]
        public void BienMat()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var site = LotCommands.LoadSite(doc!.Database);
            List<string> names;
            using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction()) names = CivilHelpers.SurfaceNames(doc.Database, tr);
            ed.WriteMessage("\n[YFaster] Mặt trong bản vẽ: " + string.Join(", ", names));
            string? s = Prompts.Text(ed, "Tên mặt cần lấy biên", string.IsNullOrWhiteSpace(site.DesignSurfaceName) ? (names.FirstOrDefault() ?? string.Empty) : site.DesignSurfaceName);
            if (s == null) return;
            var input = new SurfaceBorderInput { SurfaceName = s };
            bool? mk = Prompts.YesNo(ed, "Tạo lô theo biên lớn nhất?", false);
            if (mk == null) return;
            if (mk.Value)
            {
                string def = "LO" + (site.Lots.Count + 1).ToString(Iv);
                while (site.FindLot(def) != null) def += "_";
                string? n = Prompts.Text(ed, "Tên lô", def);
                if (n == null) return;
                input.LotName = n;
            }
            KhaoSatCommands.Run(ed, "YT_SN_BIENMAT", () => ServiceRunner.Run(new SurfaceBorderService(), input));
        }
    }
}
