using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Core.Services;
using YFaster.Core.ThongKe;

namespace YFaster.AutoCAD.Commands
{
    /// <summary>Duyệt đối tượng theo handle hoặc toàn bộ Model Space, lọc layer, gom số đo theo layer.</summary>
    internal static class LayerStatsCollector
    {
        public static LayerStatsResult Collect(ServiceContext context, LayerStatsInput input, string command,
                                               Func<Entity, double?> measure)
        {
            var ctx = context as AcadServiceContext ?? throw new ServiceException(command + " cần chạy trong AutoCAD.");
            var tr = ctx.Transaction;
            var accept = LayerStatsBuilder.LayerFilter(input.Layers);
            IEnumerable<ObjectId> ids;
            if (input.Handles != null && input.Handles.Count > 0)
            {
                var list = new List<ObjectId>();
                foreach (var h in input.Handles) list.Add(DrawingHelpers.FromHandle(ctx.Database, h, "đối tượng"));
                ids = list;
            }
            else
            {
                var bt = (BlockTable)tr.GetObject(ctx.Database.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                var all = new List<ObjectId>();
                foreach (ObjectId id in ms) all.Add(id);
                ids = all;
            }

            var items = new List<KeyValuePair<string, double>>();
            int skipped = 0;
            foreach (ObjectId id in ids)
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent) || !accept(ent.Layer)) continue;
                double? v;
                try { v = measure(ent); }
                catch (Exception) { v = null; skipped++; continue; } // hình học suy biến
                if (v.HasValue) items.Add(new KeyValuePair<string, double>(ent.Layer, v.Value));
            }
            return LayerStatsBuilder.Build(items, skipped);
        }

        /// <summary>Chiều dài: Line, Arc, Circle, Polyline (2D/3D), Spline, Ellipse. Khác → null (không tính).</summary>
        public static double? Length(Entity e)
        {
            if (!(e is Curve c) || e is Ray || e is Xline) return null;
            return c.GetDistanceAtParameter(c.EndParam) - c.GetDistanceAtParameter(c.StartParam);
        }

        /// <summary>Diện tích: đường cong khép kín, Hatch, Region. Đường hở → null.</summary>
        public static double? Area(Entity e)
        {
            switch (e)
            {
                case Hatch h: return h.Area;
                case Region r: return r.Area;
                case Curve c when !(c is Ray) && !(c is Xline):
                    return c.Closed ? c.Area : (double?)null;
                default: return null;
            }
        }
    }

    /// <summary>Dịch vụ headless của YT_TONGDAI.</summary>
    public sealed class LengthByLayerService : CommandService<LayerStatsInput, LayerStatsResult>
    {
        public override string CommandName => "YT_TONGDAI";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override LayerStatsResult Execute(LayerStatsInput input, ServiceContext context)
            => LayerStatsCollector.Collect(context, input, CommandName, LayerStatsCollector.Length);
    }

    /// <summary>Dịch vụ headless của YT_DIENTICH.</summary>
    public sealed class AreaByLayerService : CommandService<LayerStatsInput, LayerStatsResult>
    {
        public override string CommandName => "YT_DIENTICH";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override LayerStatsResult Execute(LayerStatsInput input, ServiceContext context)
            => LayerStatsCollector.Collect(context, input, CommandName, LayerStatsCollector.Area);
    }
}
