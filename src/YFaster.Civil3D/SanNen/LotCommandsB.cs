using System;
using System.Collections.Generic;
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

[assembly: CommandClass(typeof(YFaster.Civil3D.SanNen.LotCommandsB))]

namespace YFaster.Civil3D.SanNen
{
    /// <summary>Lệnh San nền v2 đợt B: đường phân cách, xóa theo lô, gộp ô, hiển thị.</summary>
    public sealed class LotCommandsB
    {
        [CommandMethod("YT_SN_PHANCACH")]
        [RibbonCommand(Discipline.SanNen, "Đường\nphân cách", Glyph = "≈", Order = 12, Large = false,
            TooltipTitle = "Đường phân cách đào đắp",
            Tooltip = "Vẽ đường h = 0 (ranh giới đào và đắp) trong các lô, layer YT_SN_PHANCACH.",
            Description = "Vẽ đường phân cách đào đắp (h = Z thiết kế − Z tự nhiên = 0) trong các lô (LotNames rỗng = mọi lô). Lấy h tại nút lưới mịn "
                + "cùng gốc và hướng với lưới tính, bước Step (mặc định cạnh ô / 4), chia tam giác như cách Tam giác rồi dò h = 0. "
                + "Polyline trên layer YT_SN_PHANCACH, gắn XData lô. DeleteOld xóa đường cũ của các lô này. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(ZeroLineService))]
        public void PhanCach()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var site = LotCommands.LoadSite(doc!.Database);
            var input = new ZeroLineInput();
            var lots = AskLots(ed, site, "Lô cần vẽ đường phân cách");
            if (lots == null) return;
            input.LotNames = lots;
            double def = site.ZeroLineStep ?? (site.CellSize / 4);
            double? step = Prompts.Double(ed, "Bước lưới mịn (m), nhỏ hơn thì đường mịn hơn", def, false, out bool cancel);
            if (cancel || !step.HasValue) return;
            input.Step = step.Value;
            KhaoSatCommands.Run(ed, "YT_SN_PHANCACH", () => ServiceRunner.Run(new ZeroLineService(), input));
        }

        [CommandMethod("YT_SN_XOALO")]
        [RibbonCommand(Discipline.SanNen, "Xóa kết quả\ntheo lô", Glyph = "⌫", Order = 13, Large = false,
            TooltipTitle = "Xóa đối tượng tool đã vẽ cho lô",
            Tooltip = "Chọn lô và loại (lưới, block ô, block nút, viền ô ghép, đường phân cách). Không xóa lô, không xóa đối tượng bạn tự vẽ.",
            Description = "Xóa các đối tượng tool đã vẽ (XData YT_SN) của các lô (LotNames rỗng = mọi lô) theo loại Kinds: Luoi, O, Nut, Ghep, PhanCach "
                + "(rỗng = mọi loại). Lô vẫn giữ trong bản vẽ; xóa block ô thì đánh dấu lô chưa tính. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(LotCleanService))]
        public void XoaLo()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var site = LotCommands.LoadSite(doc!.Database);
            var lots = AskLots(ed, site, "Lô cần xóa kết quả");
            if (lots == null) return;
            // Mỗi từ khóa một chữ cái đầu riêng, hiển thị đúng bằng từ khóa: tên hiển thị tiếng Việt trùng chữ đầu
            // ("Block ô"/"Block nút", "Nút"/"Nhãn") làm AutoCAD trả nhầm loại (lỗi 21/12: chọn gì cũng xóa block nút).
            ed.WriteMessage("\n  T = tất cả, L = lưới, O = block ô, N = block nút, G = viền ô ghép, P = đường phân cách, M = nhãn ranh lô (MLEADER), H = hatch tô màu ô.");
            string? k = Prompts.Keyword(ed, "Loại đối tượng cần xóa", "TatCa",
                ("TatCa", "TatCa"), ("Luoi", "Luoi"), ("O", "O"), ("Nut", "Nut"), ("Ghep", "Ghep"), ("PhanCach", "PhanCach"), ("MLeader", "MLeader"), ("Hatch", "Hatch"));
            if (k == null) return;
            var input = new LotCleanInput { LotNames = lots };
            var kind = KeywordKind(k);
            if (kind.HasValue) input.Kinds.Add(kind.Value);
            KhaoSatCommands.Run(ed, "YT_SN_XOALO", () => ServiceRunner.Run(new LotCleanService(), input));
        }

        [CommandMethod("YT_SN_GOPO")]
        [RibbonCommand(Discipline.SanNen, "Gộp ô", Glyph = "⊞", Order = 14, Large = false,
            TooltipTitle = "Gộp ô lẻ vào ô kề",
            Tooltip = "Chọn block ô lẻ rồi block ô kề cạnh trên bản vẽ: tool lưu ghép tay cho lô và tính lại lô đó. Có tùy chọn bỏ ghép.",
            Description = "Ghép tay ô lẻ From vào ô kề cạnh To (tên dạng H<hàng>:C<cột>) trong lô LotName, lưu vào lô (ManualMerges) rồi tính lại "
                + "và vẽ lại lô nếu Recompute. BoGhep = true: bỏ ghép tay của ô From. Ô lẻ chỉ ghép được vào ô kề cạnh, mỗi ô nhận tối đa 1 ô. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(MergeCellService))]
        public void GopO()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var db = doc!.Database;
            string? k = Prompts.Keyword(ed, "Gộp ô", "Gop", ("Gop", "Gộp"), ("BoGhep", "Bỏ ghép"));
            if (k == null) return;
            var a = PickCell(ed, db, k == "Gop" ? "Chọn block ô LẺ cần ghép" : "Chọn block ô đã ghép cần bỏ ghép");
            if (a == null) return;
            var input = new MergeCellInput { LotName = a.Value.Lot, From = a.Value.Cell, BoGhep = k == "BoGhep" };
            if (k == "Gop")
            {
                var b = PickCell(ed, db, "Chọn block ô NHẬN (kề cạnh ô " + a.Value.Cell + ")");
                if (b == null) return;
                if (!b.Value.Lot.Equals(a.Value.Lot, StringComparison.OrdinalIgnoreCase))
                {
                    ed.WriteMessage("\n[YFaster] Hai ô thuộc 2 lô khác nhau (" + a.Value.Lot + ", " + b.Value.Lot + ").");
                    return;
                }
                input.To = b.Value.Cell;
            }
            var res = KhaoSatCommands.Run(ed, "YT_SN_GOPO", () => ServiceRunner.Run(new MergeCellService(), input));
            if (res != null && res.Lots.Count > 0) LotCommands.ShowSummary(res);
        }

        [CommandMethod("YT_SN_NHANLO")]
        [RibbonCommand(Discipline.SanNen, "Nhãn\nranh lô", Glyph = "↗", Order = 16, Large = false,
            TooltipTitle = "Nhãn cao độ điểm trên ranh lô",
            Tooltip = "Ghi CĐTN, CĐTK, chênh cao tại giao lưới – ranh và đỉnh ranh bằng MLEADER kéo được ra ngoài ranh để trình bày "
                + "(hoặc block nút, hoặc không ghi). Vẽ lại các lô đã tính, giữ vị trí nhãn đã kéo.",
            Description = "Chọn cách ghi cao độ điểm trên ranh lô (Mode: NhanLo = MLEADER block YT_SN_NHANRANH, layer YT_SN_NHAN; "
                + "Block = block nút YT_SN_NUT; KhongVe) rồi tính và vẽ lại các lô (LotNames rỗng = mọi lô đã tính). "
                + "ResetPositions = false giữ vị trí nhãn người dùng đã kéo. Mode là thiết lập chung của bản vẽ. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(BoundaryLabelService))]
        public void NhanLo()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var site = LotCommands.LoadSite(doc!.Database);
            var lots = AskLots(ed, site, "Lô cần vẽ lại nhãn ranh");
            if (lots == null) return;
            string? m = Prompts.Keyword(ed, "Cách ghi điểm trên ranh lô", site.BoundaryLabels.ToString(),
                ("NhanLo", "Nhãn kéo được"), ("Block", "Block nút"), ("KhongVe", "Không ghi"));
            if (m == null) return;
            var input = new BoundaryLabelInput { LotNames = lots, Mode = (BoundaryLabelMode)Enum.Parse(typeof(BoundaryLabelMode), m) };
            if (input.Mode == BoundaryLabelMode.NhanLo)
            {
                string? k = Prompts.Keyword(ed, "Vị trí nhãn đã kéo", "Giu", ("Giu", "Giữ"), ("DatLai", "Đặt lại"));
                if (k == null) return;
                input.ResetPositions = k == "DatLai";
            }
            var res = KhaoSatCommands.Run(ed, "YT_SN_NHANLO", () => ServiceRunner.Run(new BoundaryLabelService(), input));
            if (res != null && res.Lots.Count > 0) LotCommands.ShowSummary(res);
        }

        [CommandMethod("YT_SN_HIENTHI")]
        [RibbonCommand(Discipline.SanNen, "Hiển thị\nblock", Glyph = "◐", Order = 15, Large = false,
            TooltipTitle = "Tỉ lệ và màu block san nền",
            Tooltip = "Đổi tỉ lệ block ô/nút, màu chữ ô đào, ô đắp và màu chữ cao độ nút cho block đã vẽ. Không cần tính lại.",
            Description = "Đổi hiển thị block tool đã vẽ cho các lô (LotNames rỗng = mọi lô): BlockScale (0 = mặc định 0,085 × cạnh ô), ColorCut, "
                + "ColorFill (màu chữ KhoiLuong và Caodotrungbinh theo dấu khối lượng ròng), ColorTn, ColorTk, ColorCc (màu layer YT_SN_TN, TK, CC). "
                + "Giá trị bỏ trống = giữ. Lưu ý: tỉ lệ và màu là thiết lập CHUNG của bản vẽ (lưu cho lần vẽ sau, áp cho mọi lô khi vẽ lại); "
                + "LotNames chỉ giới hạn các block được cập nhật ngay. Ghi vào bản vẽ.",
            Access = CommandAccess.Write,
            Service = typeof(DisplayService))]
        public void HienThi()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (ed == null) return;
            var site = LotCommands.LoadSite(doc!.Database);
            var input = new DisplayInput();
            double? sc = Prompts.Double(ed, "Tỉ lệ block (0 = mặc định 0,085 × cạnh ô)", site.EffectiveBlockScale(), false, out bool c1);
            if (c1 || !sc.HasValue) return;
            double eff = site.EffectiveBlockScale();
            // Giữ Enter (bằng giá trị hiện tại) thì không ghim tỉ lệ, để quy tắc tự động theo cạnh ô vẫn áp dụng
            input.BlockScale = Math.Abs(sc.Value - eff) <= Math.Max(1e-9, eff * 1e-6) ? (double?)null : sc.Value;
            double? cc = Prompts.Double(ed, "Màu chữ ô đào (1..255)", site.ColorCut, false, out bool c2);
            if (c2 || !cc.HasValue) return;
            input.ColorCut = (int)Math.Round(cc.Value);
            double? cf = Prompts.Double(ed, "Màu chữ ô đắp (1..255)", site.ColorFill, false, out bool c3);
            if (c3 || !cf.HasValue) return;
            input.ColorFill = (int)Math.Round(cf.Value);
            KhaoSatCommands.Run(ed, "YT_SN_HIENTHI", () => ServiceRunner.Run(new DisplayService(), input));
        }

        /// <summary>Từ khóa YT_SN_XOALO → loại đối tượng; TatCa (hoặc lạ) → null = mọi loại.</summary>
        internal static SanNenObjectKind? KeywordKind(string k)
            => k switch
            {
                "Luoi" => SanNenObjectKind.Luoi,
                "O" => SanNenObjectKind.O,
                "Nut" => SanNenObjectKind.Nut,
                "Ghep" => SanNenObjectKind.Ghep,
                "PhanCach" => SanNenObjectKind.PhanCach,
                "MLeader" => SanNenObjectKind.Nhan,
                "Hatch" => SanNenObjectKind.ToMau,
                _ => (SanNenObjectKind?)null,
            };

        /// <summary>Hỏi danh sách lô: Tất cả (trả danh sách rỗng) hoặc gõ tên. null = hủy.</summary>
        internal static List<string>? AskLots(Editor ed, SanNenSite site, string message)
        {
            if (site.Lots.Count == 0)
            {
                ed.WriteMessage("\n[YFaster] Chưa có lô nào. Chạy YT_SN_LO trước.");
                return null;
            }
            string? sel = Prompts.Keyword(ed, message + " (" + string.Join(", ", site.Lots.Select(l => l.Name)) + ")", "TatCa", ("TatCa", "Tất cả"), ("Chon", "Chọn tên"));
            if (sel == null) return null;
            if (sel == "TatCa") return new List<string>();
            string? names = Prompts.Text(ed, "Tên lô, cách nhau dấu phẩy", site.Lots[0].Name);
            if (names == null) return null;
            return names.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }

        /// <summary>Chọn một block ô YT_SN_O trên bản vẽ; trả (lô, tên ô).</summary>
        private static (string Lot, string Cell)? PickCell(Editor ed, Database db, string message)
        {
            while (true)
            {
                var o = new PromptEntityOptions("\n" + message + ": ");
                o.SetRejectMessage("\nChỉ chọn block ô (YT_SN_O).");
                o.AddAllowedClass(typeof(BlockReference), false);
                var r = ed.GetEntity(o);
                if (r.Status != PromptStatus.OK) return null;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var br = (BlockReference)tr.GetObject(r.ObjectId, OpenMode.ForRead);
                    var tag = SanNenDraw.ReadTag(br);
                    if (tag != null && tag.Value.Kind == SanNenDraw.KindCell)
                    {
                        foreach (ObjectId aid in br.AttributeCollection)
                        {
                            var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead);
                            if (ar.Tag.Equals("TenO", StringComparison.OrdinalIgnoreCase) && ar.TextString.Trim().Length > 0)
                                return (tag.Value.Lot, ar.TextString.Trim());
                        }
                    }
                }
                ed.WriteMessage("\n[YFaster] Đối tượng chọn không phải block ô do tool vẽ. Chọn lại.");
            }
        }
    }
}
