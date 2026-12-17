using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core.Geometry;
using YFaster.Core.GiaoThong;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.GiaoThong
{
    /// <summary>
    /// Đọc bản vẽ cho cọc nút giao tự phát sinh: tim tuyến (lấy điểm dày theo lý trình), cung bó vỉa (tuyến Curb Return của Civil 3D,
    /// ARC/đoạn cung polyline trên layer bó vỉa). Tính toán ở <see cref="JunctionFinder"/> (Core).
    /// </summary>
    internal static class JunctionReader
    {
        /// <summary>Bước lấy điểm tim tuyến (m). Lý trình sau đó được tinh chỉnh bằng Alignment.StationOffset.</summary>
        public const double Step = 1.0;

        public static List<ExtraStake> Find(AcadServiceContext ctx, StakeoutInput input, IEnumerable<string> targets, List<string> notes)
        {
            var tracks = new List<StationTrack>();
            var byName = new Dictionary<string, CivilDb.Alignment>(StringComparer.OrdinalIgnoreCase);
            var arcs = new List<CurbArc>();
            foreach (var al in AlignmentReader.All(ctx))
            {
                var type = al.AlignmentType;
                try
                {
                    if (type == CivilDb.AlignmentType.CurbReturn)
                    {
                        if (input.AutoCurbReturns) arcs.Add(new CurbArc(At(al, al.StartingStation), At(al, al.EndingStation), al.Name));
                        continue;
                    }
                    // Chỉ tim đường (Centerline) và tim đường sắt: tuyến mép đường, chỉ giới, tuyến ống... không phải tim tuyến
                    if (type != CivilDb.AlignmentType.Centerline && type != CivilDb.AlignmentType.Rail) continue;
                    tracks.Add(Track(al));
                    byName[al.Name] = al;
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Autodesk.AutoCAD.Runtime.Exception)
                {
                    notes.Add("Bỏ tuyến \"" + al.Name + "\" khi tìm nút giao: " + ex.Message);
                }
            }

            double maxR = input.CurbMaxRadius > 0 ? input.CurbMaxRadius : 50;
            if (input.AutoCurbReturns && !string.IsNullOrWhiteSpace(input.CurbLayer))
            {
                try { arcs.AddRange(LayerArcs(ctx, input.CurbLayer!.Trim(), maxR)); }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Autodesk.AutoCAD.Runtime.Exception)
                {
                    notes.Add("Không đọc được cung bó vỉa trên layer \"" + input.CurbLayer + "\": " + ex.Message);
                }
            }
            if (input.AutoCurbReturns && arcs.Count == 0)
                notes.Add("Không thấy cung bó vỉa: bản vẽ không có tuyến Curb Return" + (string.IsNullOrWhiteSpace(input.CurbLayer)
                          ? " và chưa chọn layer bó vỉa." : ", layer \"" + input.CurbLayer + "\" không có ARC/cung polyline bán kính ≤ " + maxR + " m."));

            double? Refine(string name, Pt2 p)
            {
                if (!byName.TryGetValue(name, out var al)) return null;
                double sta = 0, off = 0;
                try { al.StationOffset(p.X, p.Y, ref sta, ref off); return sta; }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Autodesk.AutoCAD.Runtime.Exception) { return null; }
            }

            return JunctionFinder.Find(targets, tracks, input, arcs, Refine, notes);
        }

        /// <summary>Tim tuyến dạng điểm dày: mỗi <see cref="Step"/> m và mọi điểm đầu/cuối phân đoạn.</summary>
        public static StationTrack Track(CivilDb.Alignment al)
        {
            double s0 = al.StartingStation, s1 = al.EndingStation;
            var stations = new SortedSet<double> { s0, s1 };
            for (double s = s0 + Step; s < s1; s += Step) stations.Add(s);
            foreach (CivilDb.AlignmentEntity ent in al.Entities)
                for (int j = 0; j < ent.SubEntityCount; j++)
                {
                    var sub = ent[j];
                    if (sub.StartStation > s0 && sub.StartStation < s1) stations.Add(sub.StartStation);
                    if (sub.EndStation > s0 && sub.EndStation < s1) stations.Add(sub.EndStation);
                }
            return new StationTrack(al.Name, stations.Select(s => (s, At(al, s))));
        }

        private static Pt2 At(CivilDb.Alignment al, double station)
        {
            double e = 0, n = 0;
            al.PointLocation(station, 0.0, ref e, ref n);
            return new Pt2(e, n);
        }

        /// <summary>ARC và đoạn cung của polyline trên layer bó vỉa, bán kính ≤ <paramref name="maxRadius"/>.</summary>
        private static IEnumerable<CurbArc> LayerArcs(AcadServiceContext ctx, string layer, double maxRadius)
        {
            var tr = ctx.Transaction;
            var bt = (BlockTable)tr.GetObject(ctx.Database.BlockTableId, OpenMode.ForRead);
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            var list = new List<CurbArc>();
            foreach (ObjectId id in ms)
            {
                string dxf = id.ObjectClass.DxfName;
                if (dxf != "ARC" && dxf != "LWPOLYLINE") continue;
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent) || !string.Equals(ent.Layer, layer, StringComparison.OrdinalIgnoreCase)) continue;
                if (ent is Arc arc)
                {
                    if (arc.Radius <= maxRadius)
                        list.Add(new CurbArc(new Pt2(arc.StartPoint.X, arc.StartPoint.Y), new Pt2(arc.EndPoint.X, arc.EndPoint.Y), "ARC R" + arc.Radius.ToString("0.##")));
                }
                else if (ent is Polyline pl)
                {
                    int n = pl.NumberOfVertices, segs = pl.Closed ? n : n - 1;
                    for (int i = 0; i < segs; i++)
                    {
                        if (pl.GetSegmentType(i) != SegmentType.Arc) continue;
                        var a = pl.GetArcSegment2dAt(i);
                        if (a.Radius > maxRadius) continue;
                        var p0 = pl.GetPoint3dAt(i); // WCS (GetPoint2dAt trả tọa độ OCS)
                        var p1 = pl.GetPoint3dAt((i + 1) % n);
                        list.Add(new CurbArc(new Pt2(p0.X, p0.Y), new Pt2(p1.X, p1.Y), "polyline R" + a.Radius.ToString("0.##")));
                    }
                }
            }
            return list;
        }
    }
}
