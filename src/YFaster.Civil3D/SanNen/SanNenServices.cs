using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core.SanNen;
using YFaster.Core.Services;

namespace YFaster.Civil3D.SanNen
{
    /// <summary>YT_SN_KLNHANH: khối lượng đào đắp một ranh theo lưới ô vuông thẳng (cách làm v1), vẽ lưới và ghi .xlsx.</summary>
    public sealed class GridVolumeService : CommandService<GridVolumeInput, GridVolumeResult>
    {
        public override string CommandName => "YT_SN_KLNHANH";
        public override CommandAccess Access => CommandAccess.Write;

        protected override GridVolumeResult Execute(GridVolumeInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            if (!(input.CellSize > 0)) throw new ServiceException("Cạnh ô lưới phải > 0.");
            var eg = CivilHelpers.RequireSurface(ctx, input.ExistingSurfaceName, "tự nhiên");
            var design = CivilHelpers.DesignSampler(ctx, input.DesignSource, input.DesignSurfaceName, input.Plane);
            var boundary = DrawingHelpers.ReadClosedBoundary(ctx.Transaction,
                DrawingHelpers.FromHandle(ctx.Database, input.BoundaryHandle, "ranh giới san nền"));

            GridVolumeResult res;
            try
            {
                res = GridVolumeCalculator.Compute(boundary, input.CellSize, input.SnapOrigin, input.Method, CivilHelpers.Sampler(eg), design,
                                                   input.MergeBelowPercent, input.AreaName, input.ManualMerges);
            }
            catch (ArgumentException ex)
            {
                throw new ServiceException(ex.Message, ex);
            }

            if (context.DryRun)
            {
                context.Info("Xem trước: " + res.Cells.Count + " ô; đào " + F(res.TotalCut) + " m³, đắp " + F(res.TotalFill) + " m³. Không vẽ, không ghi tệp.");
                return res;
            }

            if (input.DrawGrid) Draw(ctx, res, input);
            if (!string.IsNullOrWhiteSpace(input.ExcelPath))
            {
                GridVolumeCalculator.ToWorkbook(res).Save(input.ExcelPath!);
                res.ExcelPath = input.ExcelPath!;
            }
            context.Info(res.Cells.Count + " ô, diện tích " + F(res.ComputedArea) + " m²: đào " + F(res.TotalCut) + " m³, đắp "
                         + F(res.TotalFill) + " m³, chênh (đắp − đào) " + F(res.Balance) + " m³.");
            foreach (var n in res.Notes) context.Warn(n);
            return res;
        }

        private static void Draw(AcadServiceContext ctx, GridVolumeResult r, GridVolumeInput input)
        {
            var tr = ctx.Transaction;
            var db = ctx.Database;
            string prefix = string.IsNullOrWhiteSpace(input.LayerPrefix) ? "YT_SN" : input.LayerPrefix.Trim();
            string lGrid = prefix + "_LUOI", lNode = prefix + "_CAODO", lVol = prefix + "_KHOILUONG";
            DrawingHelpers.EnsureLayer(tr, db, lGrid, 8);
            DrawingHelpers.EnsureLayer(tr, db, lNode, 3);
            DrawingHelpers.EnsureLayer(tr, db, lVol, 2);
            var style = DrawingHelpers.EnsureUnicodeTextStyle(tr, db);

            double a = r.CellSize;
            double th = input.TextHeight.HasValue && input.TextHeight.Value > 0 ? input.TextHeight.Value : a / 12;
            double x0 = r.OriginX, y0 = r.OriginY, x1 = x0 + (r.Columns * a), y1 = y0 + (r.Rows * a);
            for (int i = 0; i <= r.Columns; i++)
                DrawingHelpers.AddToModelSpace(tr, db, new Line(new Point3d(x0 + (i * a), y0, 0), new Point3d(x0 + (i * a), y1, 0)) { Layer = lGrid });
            for (int j = 0; j <= r.Rows; j++)
                DrawingHelpers.AddToModelSpace(tr, db, new Line(new Point3d(x0, y0 + (j * a), 0), new Point3d(x1, y0 + (j * a), 0)) { Layer = lGrid });

            // Nút: trên phải = cao độ thiết kế, dưới phải = cao độ tự nhiên, trên trái = h (+ đắp / − đào)
            double off = th * 0.4;
            foreach (var n in r.Nodes)
            {
                if (n.DesignZ.HasValue)
                    DrawingHelpers.AddText(tr, db, n.DesignZ.Value.ToString("0.00", CultureInfo.InvariantCulture),
                        new Point3d(n.X + off, n.Y + off, 0), th, lNode, AttachmentPoint.BottomLeft, style);
                if (n.ExistingZ.HasValue)
                    DrawingHelpers.AddText(tr, db, n.ExistingZ.Value.ToString("0.00", CultureInfo.InvariantCulture),
                        new Point3d(n.X + off, n.Y - off, 0), th, lNode, AttachmentPoint.TopLeft, style);
                if (n.Height.HasValue)
                    DrawingHelpers.AddText(tr, db, (n.Height.Value >= 0 ? "+" : "") + n.Height.Value.ToString("0.00", CultureInfo.InvariantCulture),
                        new Point3d(n.X - off, n.Y + off, 0), th, lNode, AttachmentPoint.BottomRight, style);
            }

            // Ô: tên ở giữa, khối lượng đào/đắp bên dưới
            foreach (var c in r.Cells)
            {
                var center = new Point3d(x0 + ((c.I + 0.5) * a), y0 + ((c.J + 0.5) * a), 0);
                DrawingHelpers.AddText(tr, db, c.Name, center + new Vector3d(0, th * 0.8, 0), th * 1.2, lVol, AttachmentPoint.MiddleCenter, style);
                string vol = c.Status == CellStatus.ThieuCaoDo ? "Thiếu cao độ"
                    : (c.Cut > 0 ? "Đào " + c.Cut.ToString("0.0", CultureInfo.InvariantCulture) : string.Empty)
                      + (c.Cut > 0 && c.Fill > 0 ? " / " : string.Empty)
                      + (c.Fill > 0 ? "Đắp " + c.Fill.ToString("0.0", CultureInfo.InvariantCulture) : string.Empty);
                if (vol.Length > 0)
                    DrawingHelpers.AddText(tr, db, vol, center - new Vector3d(0, th * 0.8, 0), th, lVol, AttachmentPoint.MiddleCenter, style);
            }
        }

        private static string F(double v) => v.ToString("N2", CultureInfo.CurrentCulture);
    }

    /// <summary>YT_SN_DOCDOC: độ dốc mặt thiết kế theo ô, so với ngưỡng tối thiểu/tối đa.</summary>
    public sealed class SlopeCheckService : CommandService<SlopeCheckInput, SlopeCheckResult>
    {
        public override string CommandName => "YT_SN_DOCDOC";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override SlopeCheckResult Execute(SlopeCheckInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            if (!(input.CellSize > 0)) throw new ServiceException("Cạnh ô lưới phải > 0.");
            var design = CivilHelpers.DesignSampler(ctx, input.DesignSource, input.DesignSurfaceName, input.Plane);
            var boundary = DrawingHelpers.ReadClosedBoundary(ctx.Transaction,
                DrawingHelpers.FromHandle(ctx.Database, input.BoundaryHandle, "ranh giới"));

            var notes = new List<string>();
            double? min = input.MinSlopePercent ?? StandardsProvider.TryGetValue("sn.doc_san_nen_toi_thieu", notes);

            SlopeCheckResult res;
            try
            {
                res = SlopeChecker.Check(boundary, input.CellSize, input.SnapOrigin, design, min, input.MaxSlopePercent);
            }
            catch (ArgumentException ex)
            {
                throw new ServiceException(ex.Message, ex);
            }
            if (!input.MinSlopePercent.HasValue) res.Notes.InsertRange(0, notes);
            return res;
        }
    }
}
