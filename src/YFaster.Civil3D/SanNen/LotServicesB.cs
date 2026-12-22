using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;
using YFaster.Core.Services;

namespace YFaster.Civil3D.SanNen
{
    /// <summary>YT_SN_PHANCACH: đường phân cách đào đắp (h = 0) trong từng lô, trên lưới mịn cùng gốc và hướng với lưới tính.</summary>
    public sealed class ZeroLineService : CommandService<ZeroLineInput, ZeroLineResult>
    {
        public override string CommandName => "YT_SN_PHANCACH";
        public override CommandAccess Access => CommandAccess.Write;

        protected override ZeroLineResult Execute(ZeroLineInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var tr = ctx.Transaction;
            var db = ctx.Database;
            var site = SiteStore.Load(tr, db);
            if (site.Lots.Count == 0) throw new ServiceException("Chưa có lô nào. Chạy YT_SN_LO và YT_SN_LUOI trước.");
            if (string.IsNullOrWhiteSpace(site.ExistingSurfaceName)) throw new ServiceException("Chưa chọn mặt tự nhiên. Chạy YT_SN_LUOI trước.");
            double step = input.Step ?? site.ZeroLineStep ?? (site.CellSize / 4);
            if (!(step > 0)) throw new ServiceException("Bước lưới mịn phải > 0.");

            var lots = input.LotNames == null || input.LotNames.Count == 0
                ? site.Lots.ToList()
                : input.LotNames.Select(n => SiteStore.RequireLot(site, n)).Distinct().ToList();
            var frame = new GridFrame(site.BaseX, site.BaseY, site.GridAngleDeg);
            var eg = CivilHelpers.Sampler(CivilHelpers.RequireSurface(ctx, site.ExistingSurfaceName, "tự nhiên"));
            ElevationSampler Local(ElevationSampler s) => (u, v) => { var w = frame.ToWorld(u, v); return s(w.X, w.Y); };

            var res = new ZeroLineResult { Step = step };
            var lines = new List<(string Lot, List<Pt2> Pts)>();
            foreach (var l in lots)
            {
                var b = DrawingHelpers.ReadClosedBoundary(tr, DrawingHelpers.FromHandle(db, l.BoundaryHandle, "ranh lô " + l.Name));
                var (design, _) = MultiLotVolumeService.LotDesign(ctx, site, l);
                ZeroContourResult zc;
                try
                {
                    zc = ZeroContour.Trace(b.Select(frame.ToLocal).ToList(), step, 0, 0, Local(eg), Local(design));
                }
                catch (ArgumentException ex)
                {
                    throw new ServiceException("Lô " + l.Name + ": " + ex.Message, ex);
                }
                res.LengthByLot[l.Name] = zc.TotalLength;
                res.TotalLength += zc.TotalLength;
                if (zc.Lines.Count == 0) res.Notes.Add("Lô " + l.Name + ": không có đường h = 0 (toàn lô đào hoặc toàn lô đắp).");
                if (zc.MissingNodes > 0) res.Notes.Add("Lô " + l.Name + ": " + zc.MissingNodes + " nút lưới mịn ngoài mặt TN/TK, bỏ qua phần đó.");
                foreach (var ln in zc.Lines) lines.Add((l.Name.Trim(), ln.Select(p => frame.ToWorld(p)).ToList()));
            }
            res.LineCount = lines.Count;

            string summary = res.LineCount + " đường phân cách, dài " + res.TotalLength.ToString("N1", CultureInfo.CurrentCulture) + " m (bước " + step.ToString("0.###", CultureInfo.CurrentCulture) + " m).";
            if (context.DryRun)
            {
                context.Info("Xem trước: " + summary + " Không vẽ.");
                return res;
            }

            SanNenDraw.EnsureRegApp(tr, db);
            SanNenDraw.EnsureLayers(tr, db);
            if (input.DeleteOld)
            {
                int del = SanNenDraw.DeleteTagged(tr, db, lots.Select(l => l.Name).ToList(), new[] { SanNenDraw.KindZero });
                if (del > 0) context.Info("Đã xóa " + del + " đường phân cách cũ.");
            }
            foreach (var (lot, pts) in lines)
            {
                bool closed = pts.Count > 3 && Math.Abs(pts[0].X - pts[pts.Count - 1].X) < 1e-6 && Math.Abs(pts[0].Y - pts[pts.Count - 1].Y) < 1e-6;
                int n = closed ? pts.Count - 1 : pts.Count;
                var pl = new Polyline();
                for (int k = 0; k < n; k++) pl.AddVertexAt(k, new Point2d(pts[k].X, pts[k].Y), 0, 0, 0);
                pl.Closed = closed;
                pl.Layer = SanNenDraw.LayerZero;
                DrawingHelpers.AddToModelSpace(tr, db, pl);
                SanNenDraw.Tag(pl, lot, SanNenDraw.KindZero);
            }
            if (input.Step.HasValue)
            {
                site.ZeroLineStep = input.Step.Value;
                SiteStore.Save(tr, db, site);
            }
            context.Info(summary);
            foreach (var n in res.Notes) context.Warn(n);
            return res;
        }
    }

    /// <summary>YT_SN_XOALO: xóa đối tượng tool đã vẽ cho lô theo loại. Không xóa lô, không đụng đối tượng người dùng tự vẽ.</summary>
    public sealed class LotCleanService : CommandService<LotCleanInput, LotCleanResult>
    {
        public override string CommandName => "YT_SN_XOALO";
        public override CommandAccess Access => CommandAccess.Write;

        protected override LotCleanResult Execute(LotCleanInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var site = SiteStore.Load(ctx.Transaction, ctx.Database);
            List<string>? lots = null;
            if (input.LotNames != null && input.LotNames.Count > 0)
                lots = input.LotNames.Select(n => SiteStore.RequireLot(site, n).Name).ToList();
            var kinds = input.Kinds == null || input.Kinds.Count == 0
                ? Enum.GetValues(typeof(SanNenObjectKind)).Cast<SanNenObjectKind>().ToList()
                : input.Kinds.Distinct().ToList();
            var codes = kinds.Select(SanNenDraw.KindCode).ToList();
            string what = string.Join(", ", kinds) + " của " + (lots == null ? "mọi lô" : "lô " + string.Join(", ", lots));
            if (context.DryRun)
            {
                context.Info("Xem trước: sẽ xóa " + what + ".");
                return new LotCleanResult();
            }
            int n = SanNenDraw.DeleteTagged(ctx.Transaction, ctx.Database, lots, codes);
            if (lots != null && kinds.Contains(SanNenObjectKind.ToMau)) // chú giải tô màu gắn lô "*"
                n += SanNenDraw.DeleteTagged(ctx.Transaction, ctx.Database, new[] { "*" }, new[] { SanNenDraw.KindColorMap });
            // Kết quả đã lưu giữ nguyên: YT_SN_TINHLAI vẫn tính và vẽ lại được các lô này
            context.Info("Đã xóa " + n + " đối tượng (" + what + ").");
            return new LotCleanResult { Deleted = n };
        }
    }

    /// <summary>YT_SN_NHANLO: chọn cách ghi cao độ điểm trên ranh lô (MLEADER kéo được / block nút / không) rồi vẽ lại các lô đã tính.</summary>
    public sealed class BoundaryLabelService : CommandService<BoundaryLabelInput, MultiLotResult>
    {
        public override string CommandName => "YT_SN_NHANLO";
        public override CommandAccess Access => CommandAccess.Write;

        protected override MultiLotResult Execute(BoundaryLabelInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var site = SiteStore.Load(ctx.Transaction, ctx.Database);
            var names = input.LotNames != null && input.LotNames.Count > 0
                ? input.LotNames.Select(n => SiteStore.RequireLot(site, n).Name).ToList()
                : site.Lots.Where(l => l.LastResult != null).Select(l => l.Name).ToList();
            if (names.Count == 0) throw new ServiceException("Chưa có lô nào đã tính. Chạy YT_SN_KHOILUONG trước.");
            if (input.Mode.HasValue && input.Mode.Value != site.BoundaryLabels)
            {
                site.BoundaryLabels = input.Mode.Value;
                if (!context.DryRun) SiteStore.Save(ctx.Transaction, ctx.Database, site);
            }
            context.Info("Ghi cao độ điểm trên ranh lô: " + site.BoundaryLabels + (input.ResetPositions ? ", đặt lại vị trí nhãn." : ", giữ vị trí nhãn đã kéo."));
            return new MultiLotVolumeService().Run(new MultiLotInput
            {
                LotNames = names, DeleteOld = true, KeepLabelPositions = !input.ResetPositions,
            }, context);
        }
    }

    /// <summary>YT_SN_GOPO: thêm hoặc bỏ ghép tay một ô lẻ vào ô kề, lưu vào lô rồi tính lại lô đó.</summary>
    public sealed class MergeCellService : CommandService<MergeCellInput, MultiLotResult>
    {
        private static readonly Regex CellName = new Regex(@"^H\d+:C\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Chuẩn hóa tên ô "h03:c5" → "H3:C5"; sai dạng → lỗi.</summary>
        internal static string Normalize(string name, string what)
        {
            string s = name.Trim();
            if (!CellName.IsMatch(s)) throw new ServiceException("Tên ô " + what + " \"" + name + "\" phải dạng H<hàng>:C<cột>, ví dụ H3:C12.");
            var (r, c) = Parse(s);
            return "H" + r.ToString(CultureInfo.InvariantCulture) + ":C" + c.ToString(CultureInfo.InvariantCulture);
        }

        private static (int Row, int Col) Parse(string s)
        {
            var p = s.Trim().ToUpperInvariant().Split(':');
            return (int.Parse(p[0].Substring(1), CultureInfo.InvariantCulture), int.Parse(p[1].Substring(1), CultureInfo.InvariantCulture));
        }

        public override string CommandName => "YT_SN_GOPO";
        public override CommandAccess Access => CommandAccess.Write;

        protected override MultiLotResult Execute(MergeCellInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var tr = ctx.Transaction;
            var db = ctx.Database;
            var site = SiteStore.Load(tr, db);
            var lot = SiteStore.RequireLot(site, input.LotName);
            string from = Normalize(input.From ?? string.Empty, "lẻ");
            // Bỏ ghép: chọn được cả ô nhận (block ô ghép mang tên ô nhận) lẫn ô lẻ
            int removed = lot.ManualMerges.RemoveAll(m =>
            {
                var parts = m.Split('>');
                bool isFrom = parts[0].Trim().Equals(from, StringComparison.OrdinalIgnoreCase);
                bool isTo = parts.Length > 1 && parts[1].Trim().Equals(from, StringComparison.OrdinalIgnoreCase);
                return isFrom || (input.BoGhep && isTo);
            });
            if (input.BoGhep)
            {
                if (removed == 0) context.Warn("Ô " + from + " chưa có ghép tay trong lô " + lot.Name + " (ô tự ghép theo ngưỡng % không bỏ bằng lệnh này: đổi ngưỡng ở YT_SN_LUOI).");
            }
            else
            {
                string to = Normalize(input.To ?? string.Empty, "nhận");
                var (r1, c1) = Parse(from);
                var (r2, c2) = Parse(to);
                if (Math.Abs(r1 - r2) + Math.Abs(c1 - c2) != 1)
                    throw new ServiceException("Ô " + from + " và " + to + " không kề cạnh (chỉ ghép được 2 ô chung một cạnh).");
                bool Side(string m, int k, string name)
                {
                    var p = m.Split('>');
                    return p.Length == 2 && p[k].Trim().Equals(name, StringComparison.OrdinalIgnoreCase);
                }
                var conflict = lot.ManualMerges.FirstOrDefault(m => Side(m, 1, from) || Side(m, 0, to) || Side(m, 1, to));
                if (conflict != null)
                    throw new ServiceException("Xung đột với ghép tay đã có \"" + conflict + "\" (mỗi ô ghép tối đa 2 ô lưới). Bỏ ghép đó trước (YT_SN_GOPO → Bỏ ghép).");
                lot.ManualMerges.Add(from + ">" + to);
            }
            if (context.DryRun)
            {
                context.Info("Xem trước: ghép tay của lô " + lot.Name + " sẽ là: " + (lot.ManualMerges.Count == 0 ? "(không có)" : string.Join("; ", lot.ManualMerges)) + ".");
                return new MultiLotResult();
            }
            SiteStore.Save(tr, db, site);
            context.Info("Lô " + lot.Name + ": " + (input.BoGhep ? "bỏ ghép " + from : "ghép " + from + " vào " + Normalize(input.To ?? string.Empty, "nhận")) + ".");
            if (!input.Recompute) return new MultiLotResult();

            var res = new MultiLotVolumeService().Run(new MultiLotInput { LotNames = new List<string> { lot.Name }, DeleteOld = true }, context);
            string key = from + ">";
            var skipped = res.Notes.FirstOrDefault(n => n.IndexOf("\"" + key, StringComparison.OrdinalIgnoreCase) >= 0);
            if (skipped != null) context.Warn("Ghép không áp dụng được: " + skipped);
            return res;
        }
    }

    /// <summary>YT_SN_HIENTHI: đổi tỉ lệ block, màu chữ đào/đắp và màu layer chữ cao độ của block đã vẽ, không tính lại.</summary>
    public sealed class DisplayService : CommandService<DisplayInput, DisplayResult>
    {
        public override string CommandName => "YT_SN_HIENTHI";
        public override CommandAccess Access => CommandAccess.Write;

        protected override DisplayResult Execute(DisplayInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var tr = ctx.Transaction;
            var db = ctx.Database;
            var site = SiteStore.Load(tr, db);
            foreach (var c in new[] { input.ColorCut, input.ColorFill, input.ColorTn, input.ColorTk, input.ColorCc })
                if (c.HasValue && (c.Value < 1 || c.Value > 255)) throw new ServiceException("Màu phải là chỉ số 1..255.");
            if (input.BlockScale.HasValue && input.BlockScale.Value < 0) throw new ServiceException("Tỉ lệ block phải ≥ 0.");

            HashSet<string>? lots = null;
            if (input.LotNames != null && input.LotNames.Count > 0)
                lots = new HashSet<string>(input.LotNames.Select(n => SiteStore.RequireLot(site, n).Name), StringComparer.OrdinalIgnoreCase);

            if (input.BlockScale.HasValue) site.BlockScale = input.BlockScale.Value > 0 ? input.BlockScale.Value : (double?)null;
            if (input.ColorCut.HasValue) site.ColorCut = input.ColorCut.Value;
            if (input.ColorFill.HasValue) site.ColorFill = input.ColorFill.Value;
            var res = new DisplayResult { Site = site };
            if (context.DryRun)
            {
                context.Info("Xem trước: tỉ lệ block " + site.EffectiveBlockScale().ToString("0.###", CultureInfo.CurrentCulture)
                             + ", màu đào " + site.ColorCut + ", màu đắp " + site.ColorFill + ".");
                return res;
            }

            double scale = site.EffectiveBlockScale();
            short cut = SanNenDraw.CutColor(site), fill = SanNenDraw.FillColor(site);
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                if (id.IsErased) continue;
                var obj = tr.GetObject(id, OpenMode.ForRead);
                if (obj is MLeader ml && input.BlockScale.HasValue)
                {
                    // Nhãn ranh lô: đổi tỉ lệ block nội dung và mũi tên, giữ vị trí nhãn
                    var lt0 = SanNenDraw.ReadTag(ml);
                    if (lt0 == null || lt0.Value.Kind != SanNenDraw.KindLabel || (lots != null && !lots.Contains(lt0.Value.Lot))) continue;
                    if (Math.Abs(ml.BlockScale.X - scale) <= scale * 1e-9) continue;
                    var mw = (MLeader)tr.GetObject(id, OpenMode.ForWrite, false, true);
                    mw.BlockScale = new Scale3d(scale);
                    mw.ArrowSize = 0.4 * scale;
                    res.Updated++;
                    continue;
                }
                if (!(obj is BlockReference br)) continue;
                var tag = SanNenDraw.ReadTag(br);
                if (tag == null || (lots != null && !lots.Contains(tag.Value.Lot))) continue;
                bool isCell = tag.Value.Kind == SanNenDraw.KindCell, isNode = tag.Value.Kind == SanNenDraw.KindNode;
                if (!isCell && !isNode) continue;
                bool changed = false;
                bool rescale = input.BlockScale.HasValue && br.ScaleFactors.X > 0 && Math.Abs(br.ScaleFactors.X - scale) > scale * 1e-9;
                if (rescale)
                {
                    // Mở ghi cả khi layer bị khóa (forceOpenOnLockedLayer); thuộc tính đi theo block khi TransformBy
                    var w = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                    w.TransformBy(Matrix3d.Scaling(scale / w.ScaleFactors.X, w.Position));
                    changed = true;
                }
                if (isCell && (input.ColorCut.HasValue || input.ColorFill.HasValue))
                {
                    var atts = br.AttributeCollection.Cast<ObjectId>().Select(a => (AttributeReference)tr.GetObject(a, OpenMode.ForRead)).ToList();
                    var kl = atts.FirstOrDefault(a => a.Tag.Equals("KhoiLuong", StringComparison.OrdinalIgnoreCase));
                    string txt = kl?.TextString.Trim() ?? string.Empty;
                    if (txt.Length > 0 && txt != "?")
                    {
                        short col = txt.StartsWith("-", StringComparison.Ordinal) ? cut : fill; // "-0.00" vẫn là ô đào như lúc vẽ
                        foreach (var a in atts.Where(a => a.Tag.Equals("KhoiLuong", StringComparison.OrdinalIgnoreCase) || a.Tag.Equals("Caodotrungbinh", StringComparison.OrdinalIgnoreCase)))
                        {
                            if (a.ColorIndex == col) continue;
                            var aw = (AttributeReference)tr.GetObject(a.ObjectId, OpenMode.ForWrite, false, true);
                            aw.ColorIndex = col;
                            changed = true;
                        }
                    }
                }
                if (changed) res.Updated++;
            }

            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            void LayerColor(string name, int? c)
            {
                if (!c.HasValue || !lt.Has(name)) return;
                var rec = (LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForWrite);
                rec.Color = Color.FromColorIndex(ColorMethod.ByAci, (short)c.Value);
            }
            LayerColor(SanNenDraw.LayerTn, input.ColorTn);
            LayerColor(SanNenDraw.LayerTk, input.ColorTk);
            LayerColor(SanNenDraw.LayerCc, input.ColorCc);

            SiteStore.Save(tr, db, site);
            context.Info("Đã cập nhật " + res.Updated + " block" + (lots == null ? "" : " của lô " + string.Join(", ", lots)) + ".");
            return res;
        }
    }
}
