using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core.Export;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;
using YFaster.Core.Services;

namespace YFaster.Civil3D.SanNen
{
    /// <summary>YT_SN_LO: thêm, sửa, xóa lô san nền (lưu trong bản vẽ).</summary>
    public sealed class LotEditService : CommandService<LotEditInput, SanNenSite>
    {
        public override string CommandName => "YT_SN_LO";
        public override CommandAccess Access => CommandAccess.Write;

        protected override SanNenSite Execute(LotEditInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var lot = input.Lot ?? throw new ServiceException("Thiếu Lot.");
            string name = (lot.Name ?? string.Empty).Trim();
            if (name.Length == 0) throw new ServiceException("Tên lô không được để trống.");
            lot.Name = name;
            var site = SiteStore.Load(ctx.Transaction, ctx.Database);
            var existing = site.FindLot(name);

            if (input.Action == LotAction.Xoa)
            {
                if (existing == null) throw new ServiceException("Không có lô \"" + name + "\".");
                if (context.DryRun) { context.Info("Xem trước: xóa lô " + name + "."); return site; }
                site.Lots.Remove(existing);
                int n = SanNenDraw.DeleteTagged(ctx.Transaction, ctx.Database, new[] { name }, null);
                SiteStore.Save(ctx.Transaction, ctx.Database, site);
                context.Info("Đã xóa lô " + name + " và " + n + " đối tượng tool đã vẽ cho lô.");
                return site;
            }

            // Kiểm tra ranh và mặt thiết kế riêng
            var boundary = DrawingHelpers.ReadClosedBoundary(ctx.Transaction, DrawingHelpers.FromHandle(ctx.Database, lot.BoundaryHandle, "ranh lô"));
            double area = Polygon2D.Area(boundary);
            if (!string.IsNullOrWhiteSpace(lot.DesignSurfaceName)) CivilHelpers.RequireSurface(ctx, lot.DesignSurfaceName, "thiết kế của lô");
            if (string.IsNullOrWhiteSpace(lot.DesignSurfaceName)) lot.DesignSurfaceName = null;

            if (input.Action == LotAction.Them)
            {
                if (existing != null) throw new ServiceException("Đã có lô \"" + name + "\". Dùng Sua để sửa.");
                site.Lots.Add(lot);
            }
            else
            {
                if (existing == null) throw new ServiceException("Không có lô \"" + name + "\" để sửa.");
                lot.LastResult = null; // ranh/mặt đổi → kết quả cũ không còn đúng
                site.Lots[site.Lots.IndexOf(existing)] = lot;
            }
            if (context.DryRun) { context.Info("Xem trước: lô " + name + ", diện tích " + area.ToString("N2", CultureInfo.CurrentCulture) + " m²."); return site; }
            SiteStore.Save(ctx.Transaction, ctx.Database, site);
            context.Info((input.Action == LotAction.Them ? "Đã thêm" : "Đã sửa") + " lô " + name + ", diện tích "
                         + area.ToString("N2", CultureInfo.CurrentCulture) + " m². Mặt thiết kế: "
                         + (lot.DesignElevation.HasValue ? "cốt san " + lot.DesignElevation.Value.ToString("0.00", CultureInfo.InvariantCulture)
                            : lot.DesignSurfaceName ?? "chung") + ".");
            return site;
        }
    }

    /// <summary>YT_SN_LUOI: thiết lập lưới chung (mặt, cạnh ô, góc xoay, gốc) và vẽ lưới cắt theo ranh lô.</summary>
    public sealed class GridSetupService : CommandService<GridSetupInput, GridSetupResult>
    {
        public override string CommandName => "YT_SN_LUOI";
        public override CommandAccess Access => CommandAccess.Write;

        protected override GridSetupResult Execute(GridSetupInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var tr = ctx.Transaction;
            var db = ctx.Database;
            var site = SiteStore.Load(tr, db);
            if (site.Lots.Count == 0) throw new ServiceException("Chưa có lô nào. Chạy YT_SN_LO để thêm lô trước.");

            if (!string.IsNullOrWhiteSpace(input.ExistingSurfaceName)) site.ExistingSurfaceName = CivilHelpers.RequireSurface(ctx, input.ExistingSurfaceName, "tự nhiên").Name;
            if (!string.IsNullOrWhiteSpace(input.DesignSurfaceName)) site.DesignSurfaceName = CivilHelpers.RequireSurface(ctx, input.DesignSurfaceName, "thiết kế").Name;
            if (input.CellSize.HasValue)
            {
                if (!(input.CellSize.Value > 0)) throw new ServiceException("Cạnh ô phải > 0.");
                site.CellSize = input.CellSize.Value;
            }
            if (input.MergeBelowPercent.HasValue)
            {
                if (input.MergeBelowPercent.Value < 0 || input.MergeBelowPercent.Value >= 100) throw new ServiceException("Tỉ lệ ghép ô lẻ phải trong [0, 100) %.");
                site.MergeBelowPercent = input.MergeBelowPercent.Value; // 0 = không ghép (null không lưu được qua JSON vì bị bỏ, sẽ về mặc định)
            }

            var bounds = site.Lots.ToDictionary(l => l.Name, l => DrawingHelpers.ReadClosedBoundary(tr, DrawingHelpers.FromHandle(db, l.BoundaryHandle, "ranh lô " + l.Name)), StringComparer.OrdinalIgnoreCase);
            var allPts = bounds.Values.SelectMany(p => p).ToList();
            double angle = input.AngleMode == GridAngleMode.TuDong ? GridFrame.MinAreaRectangleAngle(allPts) : GridFrame.NormalizeAngle(input.GridAngleDeg);
            GridFrame frame = input.BaseX.HasValue && input.BaseY.HasValue
                ? new GridFrame(input.BaseX.Value, input.BaseY.Value, angle)
                : GridFrame.Fit(allPts, angle);
            site.GridAngleDeg = frame.AngleDeg;
            site.AngleMode = input.AngleMode;
            site.BaseX = frame.BaseX;
            site.BaseY = frame.BaseY;
            foreach (var l in site.Lots) l.LastResult = null;

            var res = new GridSetupResult { Site = site };
            // Ước tính số ô: lưới chung phủ từng lô
            var local = bounds.Values.Select(frame.ToLocal).ToList();
            var grid = GridDefinition.Cover(local.SelectMany(p => p).ToList(), site.CellSize, true);
            foreach (var poly in local)
            {
                var segs = MultiLotCalculator.ClipGridLines(poly, grid);
                res.SegmentCount += segs.Count;
                double minX = poly.Min(p => p.X), maxX = poly.Max(p => p.X), minY = poly.Min(p => p.Y), maxY = poly.Max(p => p.Y);
                res.CellEstimate += (int)(Math.Ceiling((maxX - minX) / site.CellSize) * Math.Ceiling((maxY - minY) / site.CellSize));
            }
            if (res.CellEstimate > 5000) res.Notes.Add("Khoảng " + res.CellEstimate + " ô: bản vẽ sẽ nặng khi vẽ block. Cân nhắc tăng cạnh ô.");

            string info = "Lưới " + site.CellSize.ToString("0.##", CultureInfo.InvariantCulture) + " m, góc " + site.GridAngleDeg.ToString("0.####", CultureInfo.InvariantCulture)
                          + "°, gốc (" + site.BaseX.ToString("0.###", CultureInfo.InvariantCulture) + ", " + site.BaseY.ToString("0.###", CultureInfo.InvariantCulture) + "), "
                          + site.Lots.Count + " lô.";
            if (context.DryRun) { context.Info("Xem trước: " + info); return res; }

            SiteStore.Save(tr, db, site);
            if (input.DrawGrid)
            {
                SanNenDraw.EnsureRegApp(tr, db);
                SanNenDraw.EnsureLayers(tr, db);
                SanNenDraw.DeleteTagged(tr, db, null, new[] { SanNenDraw.KindGrid });
                for (int k = 0; k < local.Count; k++)
                {
                    string lotName = bounds.Keys.ElementAt(k);
                    foreach (var (a, b) in MultiLotCalculator.ClipGridLines(local[k], grid))
                    {
                        var wa = frame.ToWorld(a);
                        var wb = frame.ToWorld(b);
                        var ln = new Line(new Point3d(wa.X, wa.Y, 0), new Point3d(wb.X, wb.Y, 0)) { Layer = SanNenDraw.LayerGrid };
                        DrawingHelpers.AddToModelSpace(tr, db, ln);
                        SanNenDraw.Tag(ln, lotName, SanNenDraw.KindGrid);
                    }
                }
            }
            context.Info(info + " Đã vẽ " + res.SegmentCount + " đoạn lưới.");
            foreach (var n in res.Notes) context.Warn(n);
            return res;
        }
    }

    /// <summary>YT_SN_KHOILUONG: tính khối lượng các lô đã lưu trên lưới chung, vẽ block, xuất Excel, chèn bảng CAD.</summary>
    public sealed class MultiLotVolumeService : CommandService<MultiLotInput, MultiLotResult>
    {
        public override string CommandName => "YT_SN_KHOILUONG";
        public override CommandAccess Access => CommandAccess.Write;

        protected override MultiLotResult Execute(MultiLotInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var tr = ctx.Transaction;
            var db = ctx.Database;
            var site = SiteStore.Load(tr, db);
            if (site.Lots.Count == 0) throw new ServiceException("Chưa có lô nào. Chạy YT_SN_LO rồi YT_SN_LUOI trước.");
            if (string.IsNullOrWhiteSpace(site.ExistingSurfaceName)) throw new ServiceException("Chưa chọn mặt tự nhiên. Chạy YT_SN_LUOI trước.");
            if (input.Decimals.HasValue && (input.Decimals.Value < 0 || input.Decimals.Value > 6)) throw new ServiceException("Số chữ số thập phân 0..6.");
            if ((input.StripDepth ?? 0) < 0 || (input.MuckDepth ?? 0) < 0) throw new ServiceException("Độ dày bóc hữu cơ, vét bùn phải ≥ 0.");
            if (input.StripDepth.HasValue) site.StripDepth = input.StripDepth.Value;
            if (input.MuckDepth.HasValue) site.MuckDepth = input.MuckDepth.Value;

            var lots = input.LotNames == null || input.LotNames.Count == 0
                ? site.Lots.ToList()
                : input.LotNames.Select(n => SiteStore.RequireLot(site, n)).Distinct().ToList();

            var eg = CivilHelpers.RequireSurface(ctx, site.ExistingSurfaceName, "tự nhiên");
            var geo = new List<LotGeometry>();
            var bounds = new Dictionary<string, List<Pt2>>(StringComparer.OrdinalIgnoreCase);
            foreach (var l in lots)
            {
                var b = DrawingHelpers.ReadClosedBoundary(tr, DrawingHelpers.FromHandle(db, l.BoundaryHandle, "ranh lô " + l.Name));
                bounds[l.Name] = b;
                var (design, designName) = LotDesign(ctx, site, l);
                geo.Add(new LotGeometry(l, b, design, designName)
                {
                    StripDepth = l.StripDepth ?? site.StripDepth,
                    MuckDepth = l.MuckDepth ?? site.MuckDepth,
                });
            }

            var calcSite = new SanNenSite
            {
                CellSize = site.CellSize,
                GridAngleDeg = site.GridAngleDeg,
                BaseX = site.BaseX,
                BaseY = site.BaseY,
                Method = input.Method ?? site.Method,
                MergeBelowPercent = site.MergeBelowPercent,
                Decimals = input.Decimals ?? site.Decimals,
            };
            MultiLotResult res;
            try
            {
                res = MultiLotCalculator.Compute(calcSite, geo, CivilHelpers.Sampler(eg));
            }
            catch (ArgumentException ex)
            {
                throw new ServiceException(ex.Message, ex);
            }

            string summary = res.Lots.Count + " lô, " + res.Lots.Sum(l => l.Cells.Count) + " ô: đắp " + F(res.TotalFill) + " m³, đào "
                             + F(res.TotalCut) + " m³, đắp − đào " + F(res.Balance) + " m³."
                             + (res.TotalStrip > 0 ? " Bóc hữu cơ " + F(res.TotalStrip) + " m³." : string.Empty)
                             + (res.TotalMuck > 0 ? " Vét bùn " + F(res.TotalMuck) + " m³." : string.Empty);
            if (input.CrossCheck && !context.DryRun) VolumeCrossCheck.Run(ctx, site, lots, bounds, res, context);
            if (context.DryRun)
            {
                context.Info("Xem trước: " + summary + " Không vẽ, không ghi tệp.");
                return res;
            }

            SanNenDraw.EnsureRegApp(tr, db);
            SanNenDraw.EnsureLayers(tr, db);
            var names = res.Lots.Select(l => l.AreaName).ToList();
            var keepLabels = input.KeepLabelPositions ? SanNenDraw.CaptureLabels(tr, db, names) : null;
            if (input.DeleteOld)
            {
                var kinds = new List<string> { SanNenDraw.KindCell, SanNenDraw.KindNode, SanNenDraw.KindMerged, SanNenDraw.KindLabel };
                if (input.DrawGrid) kinds.Add(SanNenDraw.KindGrid);
                int del = SanNenDraw.DeleteTagged(tr, db, names, kinds);
                if (del > 0) context.Info("Đã xóa " + del + " đối tượng kết quả cũ của " + names.Count + " lô.");
            }
            int drawn = 0;
            var opt = new MultiLotInput
            {
                Decimals = calcSite.Decimals, DrawGrid = input.DrawGrid, DrawCellBlocks = input.DrawCellBlocks,
                DrawNodeBlocks = input.DrawNodeBlocks, DrawMerged = input.DrawMerged,
            };
            foreach (var l in res.Lots)
                drawn += SanNenDraw.DrawLot(tr, db, res, l, bounds[l.AreaName], site, opt,
                    keepLabels != null && keepLabels.TryGetValue(l.AreaName.Trim(), out var kl) ? kl : null);

            // Lưu trạng thái từng lô
            string now = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            foreach (var l in res.Lots)
            {
                var lot = site.FindLot(l.AreaName);
                if (lot == null) continue;
                lot.LastResult = new LotSummary
                {
                    ComputedUtc = now, CellCount = l.Cells.Count, FillArea = l.TotalFillArea, Fill = l.TotalFill, CutArea = l.TotalCutArea, Cut = l.TotalCut,
                };
            }
            if (input.Method.HasValue) site.Method = input.Method.Value;
            if (input.Decimals.HasValue) site.Decimals = input.Decimals.Value;
            SiteStore.Save(tr, db, site);

            if (input.InsertTables)
            {
                double th = input.TableTextHeight.HasValue && input.TableTextHeight.Value > 0 ? input.TableTextHeight.Value : 0.125 * site.CellSize;
                var t1 = MultiLotCalculator.LotSummaryTable(res);
                var t2 = MultiLotCalculator.ColumnTable(res);
                var at = new Point3d(input.TableX, input.TableY, 0);
                var id1 = CadTableWriter.Insert(tr, db, t1, at, th, SanNenDraw.LayerTable);
                var tb1 = (Table)tr.GetObject(id1, OpenMode.ForWrite);
                SanNenDraw.Tag(tb1, "*", SanNenDraw.KindTable);
                double gap = tb1.Height + (th * 4);
                var id2 = CadTableWriter.Insert(tr, db, t2, at - new Vector3d(0, gap, 0), th, SanNenDraw.LayerTable);
                SanNenDraw.Tag((Table)tr.GetObject(id2, OpenMode.ForWrite), "*", SanNenDraw.KindTable);
            }

            if (!string.IsNullOrWhiteSpace(input.ExcelPath))
            {
                MultiLotCalculator.ToWorkbook(res).Save(input.ExcelPath!);
                res.ExcelPath = input.ExcelPath!;
            }
            context.Info(summary + " Đã vẽ " + drawn + " đối tượng.");
            foreach (var n in res.Notes) context.Warn(n);
            return res;
        }

        private static string F(double v) => v.ToString("N2", CultureInfo.CurrentCulture);

        /// <summary>Hàm cao độ thiết kế của lô: cốt san phẳng, mặt riêng hoặc mặt chung.</summary>
        internal static (ElevationSampler Sampler, string Name) LotDesign(AcadServiceContext ctx, SanNenSite site, SanNenLot l)
        {
            if (l.DesignElevation.HasValue)
            {
                double z = l.DesignElevation.Value;
                return ((x, y) => z, "Cốt san " + z.ToString("0.00", CultureInfo.InvariantCulture));
            }
            string? fg = string.IsNullOrWhiteSpace(l.DesignSurfaceName) ? site.DesignSurfaceName : l.DesignSurfaceName;
            if (string.IsNullOrWhiteSpace(fg)) throw new ServiceException("Lô " + l.Name + " chưa có mặt thiết kế (mặt chung hoặc mặt riêng).");
            var s = CivilHelpers.RequireSurface(ctx, fg, "thiết kế của lô " + l.Name);
            return (CivilHelpers.Sampler(s), s.Name);
        }
    }

    /// <summary>YT_SN_TINHLAI: tính lại, xóa kết quả cũ và vẽ lại các lô đã tính.</summary>
    public sealed class RecomputeService : CommandService<RecomputeInput, MultiLotResult>
    {
        public override string CommandName => "YT_SN_TINHLAI";
        public override CommandAccess Access => CommandAccess.Write;

        protected override MultiLotResult Execute(RecomputeInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var site = SiteStore.Load(ctx.Transaction, ctx.Database);
            var names = input.LotNames != null && input.LotNames.Count > 0
                ? input.LotNames
                : site.Lots.Where(l => l.LastResult != null).Select(l => l.Name).ToList();
            if (names.Count == 0) throw new ServiceException("Chưa có lô nào đã tính. Chạy YT_SN_KHOILUONG trước.");
            return new MultiLotVolumeService().Run(new MultiLotInput { LotNames = names, DeleteOld = true }, context);
        }
    }
}
