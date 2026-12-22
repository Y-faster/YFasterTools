using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;
using YFaster.Core.Services;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.SanNen
{
    /// <summary>
    /// Kiểm tra chéo khối lượng từng lô với Volume Surface của Civil 3D: tạo TIN Volume Surface tạm (mặt TN → mặt TK của lô),
    /// đo đào/đắp trong đa giác ranh lô (GetBoundedVolumes), rồi xóa mặt tạm.
    /// </summary>
    internal static class VolumeCrossCheck
    {
        private static string V(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        public static void Run(AcadServiceContext ctx, SanNenSite site, IReadOnlyList<SanNenLot> lots,
                               IDictionary<string, List<Pt2>> bounds, MultiLotResult res, ServiceContext context)
        {
            var eg = CivilHelpers.RequireSurface(ctx, site.ExistingSurfaceName, "tự nhiên");
            var temp = new Dictionary<string, CivilDb.TinVolumeSurface>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var r in res.Lots)
                {
                    var lot = lots.FirstOrDefault(l => l.Name.Trim().Equals(r.AreaName.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (lot == null || !bounds.TryGetValue(lot.Name, out var b)) continue;
                    if (lot.DesignElevation.HasValue)
                    {
                        context.Warn("Lô " + lot.Name + ": dùng cốt san phẳng, không có mặt TK để so với Volume Surface.");
                        continue;
                    }
                    if (r.StripDepth + r.MuckDepth > 0)
                    {
                        context.Warn("Lô " + lot.Name + ": có bóc hữu cơ/vét bùn, Volume Surface (TN → TK) không tính phần này nên không so.");
                        continue;
                    }
                    string? fg = string.IsNullOrWhiteSpace(lot.DesignSurfaceName) ? site.DesignSurfaceName : lot.DesignSurfaceName;
                    var design = CivilHelpers.RequireSurface(ctx, fg, "thiết kế của lô " + lot.Name);
                    if (!temp.TryGetValue(design.Name, out var vs))
                    {
                        string name = "YT_SN_KIEMTRA_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                        var id = CivilDb.TinVolumeSurface.Create(name, eg.ObjectId, design.ObjectId);
                        vs = (CivilDb.TinVolumeSurface)ctx.Transaction.GetObject(id, OpenMode.ForWrite);
                        temp[design.Name] = vs;
                    }
                    var poly = new Point3dCollection();
                    foreach (var p in b) poly.Add(new Point3d(p.X, p.Y, 0));
                    poly.Add(new Point3d(b[0].X, b[0].Y, 0));
                    var info = vs.GetBoundedVolumes(poly);
                    r.CheckCut = info.Cut;
                    r.CheckFill = info.Fill;
                    context.Info("Lô " + lot.Name + " (mặt TK " + design.Name + ") so với Volume Surface: đắp " + MultiLotCalculator.Pct(r.TotalFill, info.Fill)
                                 + " % (tool " + V(r.TotalFill) + " / C3D " + V(info.Fill) + " m³), đào " + MultiLotCalculator.Pct(r.TotalCut, info.Cut)
                                 + " % (tool " + V(r.TotalCut) + " / C3D " + V(info.Cut) + " m³), diện tích tool " + V(r.ComputedArea) + " m².");
                }
            }
            catch (Exception ex) when (!(ex is ServiceException))
            {
                context.Warn("Không kiểm tra chéo được với Volume Surface: " + ex.Message);
            }
            finally
            {
                foreach (var vs in temp.Values)
                {
                    try { vs.Erase(); } catch (Exception) { /* mặt tạm bị khóa: để lại, người dùng xóa tay */ }
                }
            }
        }
    }

    /// <summary>YT_SN_CANBANG: tìm cốt san phẳng hoặc độ nâng mặt TK để đất đào dùng lại vừa đủ đắp.</summary>
    public sealed class BalanceService : CommandService<BalanceInput, BalanceResult>
    {
        public override string CommandName => "YT_SN_CANBANG";
        public override CommandAccess Access => CommandAccess.Write;

        protected override BalanceResult Execute(BalanceInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var tr = ctx.Transaction;
            var db = ctx.Database;
            var site = SiteStore.Load(tr, db);
            if (site.Lots.Count == 0) throw new ServiceException("Chưa có lô nào. Chạy YT_SN_LO rồi YT_SN_LUOI trước.");
            if (string.IsNullOrWhiteSpace(site.ExistingSurfaceName)) throw new ServiceException("Chưa chọn mặt tự nhiên. Chạy YT_SN_LUOI trước.");
            if (input.ApplyElevations != null && input.ApplyElevations.Count > 0) return ApplyOnly(input, site, tr, db, context);
            if (!(input.ReuseFactor > 0) || !(input.CompactionFactor > 0)) throw new ServiceException("Hệ số dùng lại và hệ số đầm nén phải > 0.");
            var lots = input.LotNames == null || input.LotNames.Count == 0
                ? site.Lots.ToList()
                : input.LotNames.Select(n => SiteStore.RequireLot(site, n)).Distinct().ToList();

            // Mặt không đổi giữa các lần lặp: nhớ cao độ đã dò để không hỏi lại Civil 3D
            var existing = Memo(CivilHelpers.Sampler(CivilHelpers.RequireSurface(ctx, site.ExistingSurfaceName, "tự nhiên")));
            var geo = new List<(SanNenLot Lot, List<Pt2> Boundary, ElevationSampler Design)>();
            var surfOf = new Dictionary<string, string>();
            foreach (var l in lots)
            {
                if (input.Mode == BalanceMode.NangMatTK && l.DesignElevation.HasValue)
                {
                    context.Warn("Lô " + l.Name + " dùng cốt san phẳng, bỏ qua khi tìm độ nâng mặt TK (dùng chế độ CotSan).");
                    continue;
                }
                var b = DrawingHelpers.ReadClosedBoundary(tr, DrawingHelpers.FromHandle(db, l.BoundaryHandle, "ranh lô " + l.Name));
                ElevationSampler d = input.Mode == BalanceMode.CotSanPhang ? (x, y) => 0.0 : Memo(MultiLotVolumeService.LotDesign(ctx, site, l).Sampler);
                if (input.Mode == BalanceMode.NangMatTK) surfOf[l.Name] = l.DesignSurfaceName ?? site.DesignSurfaceName ?? string.Empty;
                geo.Add((l, b, d));
            }
            if (geo.Count == 0) throw new ServiceException("Không còn lô nào dùng mặt TK để tìm độ nâng.");
            var calc = new SanNenSite
            {
                CellSize = site.CellSize, GridAngleDeg = site.GridAngleDeg, BaseX = site.BaseX, BaseY = site.BaseY,
                Method = site.Method, MergeBelowPercent = site.MergeBelowPercent, Decimals = site.Decimals,
            };

            MultiLotResult Compute(IEnumerable<(SanNenLot Lot, List<Pt2> Boundary, ElevationSampler Design)> group, double x)
            {
                var g = group.Select(t =>
                {
                    var d = t.Design;
                    return new LotGeometry(t.Lot, t.Boundary, (u, v) => { var z = d(u, v); return z.HasValue ? z.Value + x : (double?)null; })
                    {
                        StripDepth = t.Lot.StripDepth ?? site.StripDepth,
                        MuckDepth = t.Lot.MuckDepth ?? site.MuckDepth,
                    };
                }).ToList();
                try { return MultiLotCalculator.Compute(calc, g, existing); }
                catch (ArgumentException ex) { throw new ServiceException(ex.Message, ex); }
            }

            var groups = input.Joint ? new List<List<(SanNenLot, List<Pt2>, ElevationSampler)>> { geo.ToList() }
                                     : geo.Select(t => new List<(SanNenLot, List<Pt2>, ElevationSampler)> { t }).ToList();
            var res = new BalanceResult { Mode = input.Mode };
            foreach (var g in groups)
            {
                var first = Compute(g, 0);
                if (first.Lots.Count == 0) { res.Notes.Add("Không tính được: " + string.Join("; ", first.Notes)); continue; }
                var (lo, hi) = EarthBalance.InitialBracket(first.Lots, input.Mode);
                BalanceLotResult b;
                try
                {
                    b = EarthBalance.Solve(x => { var r = Compute(g, x); return (r.TotalFill, r.TotalCut); }, lo, hi,
                                           input.ReuseFactor, input.CompactionFactor, input.Tolerance);
                }
                catch (ArgumentException ex) { throw new ServiceException(ex.Message, ex); }
                b.LotNames = g.Select(t => t.Item1.Name).ToList();
                b.Name = string.Join(", ", b.LotNames);
                if (b.Fill + b.Cut < 1e-9) { context.Warn(b.Name + ": không có diện tích tính được, bỏ qua."); continue; }
                res.Lots.Add(b);
                string what = input.Mode == BalanceMode.CotSanPhang ? "cốt san phẳng " + b.Value.ToString("0.000", CultureInfo.InvariantCulture)
                                                                     : "nâng mặt TK " + b.Value.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture) + " m";
                context.Info(b.Name + ": " + what + " → đắp " + b.Fill.ToString("N2", CultureInfo.CurrentCulture) + " m³, đào "
                             + b.Cut.ToString("N2", CultureInfo.CurrentCulture) + " m³" + (b.Converged ? "." : " (CHƯA hội tụ, xem lại khoảng tìm).") );
            }

            if (input.Mode == BalanceMode.NangMatTK && !input.Joint)
                foreach (var grp in res.Lots.GroupBy(b => surfOf.TryGetValue(b.LotNames[0], out var sn) ? sn : string.Empty).Where(g => g.Count() > 1))
                    if (grp.Select(b => Math.Round(b.Value, 3)).Distinct().Count() > 1)
                        context.Warn("Các lô " + string.Join(", ", grp.Select(b => b.Name)) + " dùng chung mặt " + grp.Key
                                     + " nhưng độ nâng khác nhau; một mặt chỉ nâng được một giá trị, nên chọn Chung.");
            foreach (var b in res.Lots.Where(x => !x.Converged))
                context.Warn(b.Name + ": chưa hội tụ, không lưu.");
            if (input.Apply)
            {
                if (input.Mode != BalanceMode.CotSanPhang)
                    context.Warn("Độ nâng mặt TK chỉ báo kết quả; tool không sửa mặt Civil 3D. Nâng mặt bằng Raise/Lower Surface rồi YT_SN_TINHLAI.");
                else
                {
                    var map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                    foreach (var b in res.Lots.Where(x => x.Converged))
                        foreach (var name in b.LotNames) map[name] = b.Value;
                    res.Applied = Save(map, site, tr, db, context);
                }
            }
            foreach (var n in res.Notes) context.Warn(n);
            return res;
        }
        private static BalanceResult ApplyOnly(BalanceInput input, SanNenSite site, Transaction tr, Database db, ServiceContext context)
        {
            foreach (var name in input.ApplyElevations.Keys) SiteStore.RequireLot(site, name);
            var res = new BalanceResult { Mode = BalanceMode.CotSanPhang };
            res.Applied = Save(input.ApplyElevations, site, tr, db, context);
            return res;
        }

        private static bool Save(IDictionary<string, double> elevations, SanNenSite site, Transaction tr, Database db, ServiceContext context)
        {
            if (elevations.Count == 0) return false;
            if (context.DryRun)
            {
                context.Info("Xem trước: không lưu cốt san phẳng.");
                return false;
            }
            foreach (var kv in elevations)
            {
                var lot = site.FindLot(kv.Key);
                if (lot == null) continue;
                lot.DesignElevation = Math.Round(kv.Value, 3);
                lot.LastResult = null;
            }
            SiteStore.Save(tr, db, site);
            context.Info("Đã lưu cốt san phẳng vào lô " + string.Join(", ", elevations.Keys) + ". Chạy YT_SN_KHOILUONG để vẽ lại khối lượng.");
            return true;
        }

        /// <summary>Nhớ cao độ đã dò theo tọa độ làm tròn 1 mm (mặt không đổi trong một lệnh).</summary>
        private static ElevationSampler Memo(ElevationSampler f)
        {
            var cache = new Dictionary<(long, long), double?>();
            return (x, y) =>
            {
                var k = ((long)Math.Round(x * 1000), (long)Math.Round(y * 1000));
                if (!cache.TryGetValue(k, out var z)) { z = f(x, y); cache[k] = z; }
                return z;
            };
        }
    }

    /// <summary>YT_SN_TOMAU: hatch ô theo chiều cao đào đắp trung bình, kèm chú giải.</summary>
    public sealed class ColorMapService : CommandService<ColorMapInput, ColorMapResult>
    {
        public override string CommandName => "YT_SN_TOMAU";
        public override CommandAccess Access => CommandAccess.Write;

        protected override ColorMapResult Execute(ColorMapInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var tr = ctx.Transaction;
            var db = ctx.Database;
            int n = Math.Max(1, Math.Min(5, input.Classes));
            int transp = Math.Max(0, Math.Min(90, input.Transparency));
            if (input.Step.HasValue && !(input.Step.Value > 0)) throw new ServiceException("Bước phân cấp phải > 0.");

            // Tính khối lượng theo mặt hiện tại, không vẽ block (chỉ cập nhật trạng thái lô)
            var calc = new MultiLotVolumeService().Run(new MultiLotInput
            {
                LotNames = input.LotNames ?? new List<string>(), DeleteOld = false, DrawGrid = false,
                DrawCellBlocks = false, DrawNodeBlocks = false, DrawMerged = false, KeepLabelPositions = false,
            }, context);

            var heights = calc.Lots.SelectMany(l => l.Cells.Select(c => (Lot: l.AreaName, Cell: c, H: HeightColorMap.CellHeight(c)))).ToList();
            double maxAbs = heights.Where(t => t.H.HasValue).Select(t => Math.Abs(t.H!.Value)).DefaultIfEmpty(0).Max();
            double step = input.Step ?? HeightColorMap.AutoStep(maxAbs, n);
            var res = new ColorMapResult { Step = step, Classes = HeightColorMap.Legend(step, n) };
            foreach (var t in heights.Where(t => t.H.HasValue && t.Cell.Vertices.Count >= 3))
                res.Classes.First(c => c.Index == HeightColorMap.Classify(t.H!.Value, step, n)).Count++;
            int missing = heights.Count(t => !t.H.HasValue || t.Cell.Vertices.Count < 3);
            if (missing > 0) res.Notes.Add(missing + " ô thiếu cao độ, không tô.");
            if (context.DryRun)
            {
                context.Info("Xem trước: tô " + (heights.Count - missing) + " ô, bước " + step.ToString("0.##", CultureInfo.InvariantCulture) + " m.");
                return res;
            }

            SanNenDraw.EnsureRegApp(tr, db);
            SanNenDraw.EnsureLayers(tr, db);
            var names = calc.Lots.Select(l => l.AreaName).ToList();
            SanNenDraw.DeleteTagged(tr, db, names, new[] { SanNenDraw.KindColorMap });
            SanNenDraw.DeleteTagged(tr, db, new[] { "*" }, new[] { SanNenDraw.KindColorMap }); // chú giải cũ
            var ids = new ObjectIdCollection();
            var tp = new Autodesk.AutoCAD.Colors.Transparency((byte)Math.Round(255 * (100 - transp) / 100.0));
            foreach (var t in heights.Where(t => t.H.HasValue && t.Cell.Vertices.Count >= 3))
            {
                int k = HeightColorMap.Classify(t.H!.Value, step, n);
                var h = SanNenDraw.SolidHatch(tr, db, t.Cell.Vertices.Select(v => new Pt2(v.X, v.Y)).ToList(), (short)HeightColorMap.ColorOf(k, n), tp);
                SanNenDraw.Tag(h, t.Lot, SanNenDraw.KindColorMap);
                ids.Add(h.ObjectId);
                res.Hatches++;
            }
            if (input.Legend && calc.Lots.Count > 0)
            {
                var all = calc.Lots.SelectMany(l => l.Cells.SelectMany(c => c.Vertices)).ToList();
                if (all.Count > 0)
                {
                    double maxX = all.Max(v => v.X), maxY = all.Max(v => v.Y);
                    double size = Math.Max(1, calc.CellSize * 0.4), gap = size * 0.25;
                    var style = DrawingHelpers.EnsureUnicodeTextStyle(tr, db);
                    double x0 = maxX + calc.CellSize, y = maxY;
                    var title = DrawingHelpers.AddText(tr, db, "CHIỀU CAO ĐÀO ĐẮP TB CỦA Ô (m)", new Point3d(x0, y + size * 0.6, 0), size * 0.5,
                                                       SanNenDraw.LayerColorMap, AttachmentPoint.BaseLeft, style);
                    SanNenDraw.Tag((Entity)tr.GetObject(title, OpenMode.ForWrite), "*", SanNenDraw.KindColorMap);
                    foreach (var c in res.Classes.AsEnumerable().Reverse())
                    {
                        var sq = new List<Pt2> { new Pt2(x0, y - size), new Pt2(x0 + size, y - size), new Pt2(x0 + size, y), new Pt2(x0, y) };
                        var h = SanNenDraw.SolidHatch(tr, db, sq, (short)c.Color, tp);
                        SanNenDraw.Tag(h, "*", SanNenDraw.KindColorMap);
                        var txt = DrawingHelpers.AddText(tr, db, c.Label + " (" + c.Count + " ô)", new Point3d(x0 + size * 1.4, y - size * 0.5, 0), size * 0.45,
                                                         SanNenDraw.LayerColorMap, AttachmentPoint.MiddleLeft, style);
                        SanNenDraw.Tag((Entity)tr.GetObject(txt, OpenMode.ForWrite), "*", SanNenDraw.KindColorMap);
                        y -= size + gap;
                    }
                }
            }
            // Hatch xuống dưới cùng để không che block ô, lưới
            if (ids.Count > 0)
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                var dot = (DrawOrderTable)tr.GetObject(ms.DrawOrderTableId, OpenMode.ForWrite);
                dot.MoveToBottom(ids);
            }
            context.Info("Đã tô " + res.Hatches + " ô, bước " + step.ToString("0.##", CultureInfo.InvariantCulture) + " m (layer " + SanNenDraw.LayerColorMap + ").");
            foreach (var x in res.Notes) context.Warn(x);
            return res;
        }
    }
}

namespace YFaster.Civil3D.SanNen
{
    /// <summary>
    /// YT_SN_BIENMAT: vẽ biên ngoài của mặt (ITerrainSurface.ExtractBorder, TIN hoặc Grid) thành polyline 2D khép kín, layer YT_SN_BIENMAT;
    /// tùy chọn tạo lô theo biên lớn nhất để chỉ tính phần có mặt thiết kế.
    /// </summary>
    public sealed class SurfaceBorderService : CommandService<SurfaceBorderInput, SurfaceBorderResult>
    {
        public const string LayerBorder = "YT_SN_BIENMAT";
        public override string CommandName => "YT_SN_BIENMAT";
        public override CommandAccess Access => CommandAccess.Write;

        protected override SurfaceBorderResult Execute(SurfaceBorderInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var tr = ctx.Transaction;
            var db = ctx.Database;
            var site = SiteStore.Load(tr, db);
            string? name = string.IsNullOrWhiteSpace(input.SurfaceName) ? site.DesignSurfaceName : input.SurfaceName;
            var s = CivilHelpers.RequireSurface(ctx, name, "cần lấy biên");
            if (!string.IsNullOrWhiteSpace(input.LotName) && site.FindLot(input.LotName) != null)
                throw new ServiceException("Đã có lô \"" + input.LotName!.Trim() + "\".");

            var res = new SurfaceBorderResult();
            if (context.DryRun) { context.Info("Xem trước: vẽ biên mặt " + s.Name + "."); return res; }

            if (!(s is CivilDb.ITerrainSurface terrain)) throw new ServiceException("Mặt \"" + s.Name + "\" không trích được biên (chỉ TIN/Grid surface).");
            s.UpgradeOpen();
            var extracted = terrain.ExtractBorder(Autodesk.Civil.SurfaceExtractionSettingsType.Plan);
            var rings = new List<List<Pt2>>();
            foreach (ObjectId id in extracted)
            {
                var ent = (Entity)tr.GetObject(id, OpenMode.ForWrite);
                var ring = new List<Pt2>();
                if (ent is Polyline pl) for (int i = 0; i < pl.NumberOfVertices; i++) { var p = pl.GetPoint2dAt(i); ring.Add(new Pt2(p.X, p.Y)); }
                else if (ent is Polyline3d p3)
                    foreach (ObjectId vid in p3) { var v = (PolylineVertex3d)tr.GetObject(vid, OpenMode.ForRead); ring.Add(new Pt2(v.Position.X, v.Position.Y)); }
                else if (ent is Polyline2d p2)
                    foreach (ObjectId vid in p2) { var v = (Vertex2d)tr.GetObject(vid, OpenMode.ForRead); ring.Add(new Pt2(v.Position.X, v.Position.Y)); }
                ent.Erase(); // đối tượng Civil 3D trích ra: thay bằng polyline 2D phẳng của tool
                ring = Polygon2D.Normalize(ring);
                if (ring.Count >= 3) rings.Add(ring);
            }
            if (rings.Count == 0) throw new ServiceException("Mặt \"" + s.Name + "\" không có biên (mặt rỗng?).");
            DrawingHelpers.EnsureLayer(tr, db, LayerBorder, 30);
            foreach (var ring in rings.OrderByDescending(r => Polygon2D.Area(r)))
            {
                var pl = new Polyline();
                for (int i = 0; i < ring.Count; i++) pl.AddVertexAt(i, new Point2d(ring[i].X, ring[i].Y), 0, 0, 0);
                pl.Closed = true;
                pl.Layer = LayerBorder;
                DrawingHelpers.AddToModelSpace(tr, db, pl);
                res.Handles.Add(pl.Handle.ToString());
                res.Areas.Add(Polygon2D.Area(ring));
            }
            context.Info("Đã vẽ " + rings.Count + " biên của mặt " + s.Name + " (layer " + LayerBorder + "), lớn nhất "
                         + res.Areas[0].ToString("N2", CultureInfo.CurrentCulture) + " m².");
            if (!string.IsNullOrWhiteSpace(input.LotName))
            {
                var lot = new SanNenLot { Name = input.LotName!.Trim(), BoundaryHandle = res.Handles[0] };
                if (!string.Equals(s.Name, site.DesignSurfaceName, StringComparison.OrdinalIgnoreCase)) lot.DesignSurfaceName = s.Name;
                site.Lots.Add(lot);
                SiteStore.Save(tr, db, site);
                res.LotName = lot.Name;
                context.Info("Đã tạo lô " + lot.Name + " theo biên mặt " + s.Name + ".");
                if (rings.Count > 1)
                    context.Warn("Mặt có " + rings.Count + " biên (có lỗ hoặc nhiều mảnh); lô chỉ lấy biên lớn nhất, ô nằm trong lỗ vẫn thiếu cao độ TK.");
            }
            return res;
        }
    }
}
