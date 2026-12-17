using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YFaster.Core.Geometry;

namespace YFaster.Core.GiaoThong
{
    /// <summary>Tim tuyến dạng polyline theo lý trình (lấy điểm dày từ Alignment), dùng tìm nút giao. Thuần, kiểm thử được.</summary>
    public sealed class StationTrack
    {
        public StationTrack(string name, IEnumerable<(double Station, Pt2 Point)> points)
        {
            Name = name ?? string.Empty;
            Points = (points ?? throw new ArgumentNullException(nameof(points))).OrderBy(p => p.Station).ToList();
            if (Points.Count < 2) throw new ArgumentException("Tuyến \"" + Name + "\" cần ít nhất 2 điểm.");
            for (int i = 0; i < Points.Count - 1; i += Chunk)
            {
                int last = Math.Min(i + Chunk, Points.Count - 1);
                double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                for (int k = i; k <= last; k++)
                {
                    var p = Points[k].Point;
                    x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y);
                }
                _boxes.Add((i, last, x0, y0, x1, y1));
            }
        }

        private const int Chunk = 32;
        private readonly List<(int First, int Last, double X0, double Y0, double X1, double Y1)> _boxes = new List<(int, int, double, double, double, double)>();

        public string Name { get; }
        public IReadOnlyList<(double Station, Pt2 Point)> Points { get; }
        public double StartStation => Points[0].Station;
        public double EndStation => Points[Points.Count - 1].Station;
        public Pt2 Start => Points[0].Point;
        public Pt2 End => Points[Points.Count - 1].Point;

        /// <summary>Chiếu vuông góc điểm lên tim tuyến: lý trình, độ lệch (dương = bên trái), khoảng cách. Null nếu tuyến suy biến.</summary>
        public (double Station, double Offset, double Distance)? Project(Pt2 p)
        {
            (double, double, double)? best = null;
            for (int i = 0; i < Points.Count - 1; i++)
            {
                var a = Points[i].Point; var b = Points[i + 1].Point;
                double dx = b.X - a.X, dy = b.Y - a.Y, l2 = (dx * dx) + (dy * dy);
                if (l2 < 1e-18) continue;
                double t = Math.Max(0, Math.Min(1, (((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / l2));
                double fx = a.X + (t * dx), fy = a.Y + (t * dy);
                double d = Math.Sqrt(((p.X - fx) * (p.X - fx)) + ((p.Y - fy) * (p.Y - fy)));
                if (best.HasValue && d >= best.Value.Item3) continue;
                double sta = Points[i].Station + (t * (Points[i + 1].Station - Points[i].Station));
                double cross = (dx * (p.Y - a.Y)) - (dy * (p.X - a.X));
                best = (sta, cross >= 0 ? d : -d, d);
            }
            return best;
        }

        /// <summary>Các điểm giao của hai tim tuyến (giao cắt thật, không tính chồng khít).</summary>
        public List<(double StationA, double StationB, Pt2 Point)> Cross(StationTrack other)
        {
            var hits = new List<(double, double, Pt2)>();
            foreach (var ba in _boxes)
                foreach (var bb in other._boxes)
                {
                    if (ba.X1 < bb.X0 || bb.X1 < ba.X0 || ba.Y1 < bb.Y0 || bb.Y1 < ba.Y0) continue;
                    for (int i = ba.First; i < ba.Last; i++)
                        for (int j = bb.First; j < bb.Last; j++)
                        {
                            if (!SegmentHit(Points[i].Point, Points[i + 1].Point, other.Points[j].Point, other.Points[j + 1].Point, out double t, out double u)) continue;
                            double sa = Points[i].Station + (t * (Points[i + 1].Station - Points[i].Station));
                            double sb = other.Points[j].Station + (u * (other.Points[j + 1].Station - other.Points[j].Station));
                            var a = Points[i].Point; var b = Points[i + 1].Point;
                            hits.Add((sa, sb, new Pt2(a.X + (t * (b.X - a.X)), a.Y + (t * (b.Y - a.Y)))));
                        }
                }
            // Điểm giao rơi đúng đỉnh polyline được đếm 2 lần
            var result = new List<(double, double, Pt2)>();
            foreach (var h in hits.OrderBy(h => h.Item1))
                if (!result.Any(r => Math.Abs(r.Item1 - h.Item1) < 0.01 && Math.Abs(r.Item2 - h.Item2) < 0.01)) result.Add(h);
            return result;
        }

        private static bool SegmentHit(Pt2 a, Pt2 b, Pt2 c, Pt2 d, out double t, out double u)
        {
            t = u = 0;
            double rx = b.X - a.X, ry = b.Y - a.Y, sx = d.X - c.X, sy = d.Y - c.Y;
            double den = (rx * sy) - (ry * sx);
            if (Math.Abs(den) < 1e-12) return false;
            double qx = c.X - a.X, qy = c.Y - a.Y;
            t = ((qx * sy) - (qy * sx)) / den;
            u = ((qx * ry) - (qy * rx)) / den;
            const double e = 1e-9;
            return t >= -e && t <= 1 + e && u >= -e && u <= 1 + e;
        }
    }

    /// <summary>Một cung bó vỉa: hai đầu (tiếp điểm với mép đường).</summary>
    public sealed class CurbArc
    {
        public CurbArc(Pt2 start, Pt2 end, string source) { Start = start; End = end; Source = source ?? string.Empty; }
        public Pt2 Start { get; }
        public Pt2 End { get; }
        /// <summary>Mô tả nguồn (tên Curb Return, "ARC layer X"...) để ghi chú.</summary>
        public string Source { get; }
    }

    /// <summary>
    /// Tự phát sinh cọc nút giao. HỢP ĐỒNG.
    /// - Giao tim tuyến: mọi điểm giao giữa tuyến được rải và mọi tuyến tim khác; nút chữ T (đầu/cuối một tuyến cách tim tuyến kia
    ///   ≤ <see cref="EndTolerance"/>) cũng tính, trên cả hai tuyến.
    /// - Bó vỉa: mỗi đầu cung chiếu vuông góc về tim tuyến gần nhất (|độ lệch| ≤ maxOffset, trong phạm vi lý trình); chỉ nhận cung có
    ///   hai đầu về HAI tuyến khác nhau (cung nối hai đường tại nút; cung đường cong cùng một tuyến bị bỏ).
    /// - Tên: tiền tố + số theo lý trình trên từng tuyến (NG1, NG2..., BV1, BV2...). Hai cọc cùng loại cách nhau ≤ 0,05 m gộp làm một.
    /// </summary>
    public static class JunctionFinder
    {
        /// <summary>Đầu tuyến cách tim tuyến khác không quá giá trị này (m) coi là nút chữ T.</summary>
        public const double EndTolerance = 1.0;

        /// <summary>Hai cọc cùng loại trên một tuyến gần hơn giá trị này (m) gộp.</summary>
        public const double DuplicateTolerance = 0.05;

        /// <param name="targets">Tên các tuyến được rải (chỉ phát sinh cọc trên các tuyến này).</param>
        /// <param name="tracks">Mọi tuyến tim trong bản vẽ (để tìm giao, chiếu bó vỉa).</param>
        /// <param name="arcs">Cung bó vỉa (rỗng nếu không làm bó vỉa).</param>
        /// <param name="refine">Tinh chỉnh lý trình của điểm trên tuyến (Civil 3D StationOffset). Null = dùng lý trình nội suy.</param>
        public static List<ExtraStake> Find(IEnumerable<string> targets, IReadOnlyList<StationTrack> tracks, StakeoutInput options,
                                            IEnumerable<CurbArc>? arcs = null, Func<string, Pt2, double?>? refine = null, List<string>? notes = null)
        {
            if (targets == null) throw new ArgumentNullException(nameof(targets));
            if (tracks == null) throw new ArgumentNullException(nameof(tracks));
            if (options == null) throw new ArgumentNullException(nameof(options));
            notes ??= new List<string>();
            var wanted = new HashSet<string>(targets.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()), StringComparer.OrdinalIgnoreCase);
            var hits = new List<(string Al, double Sta, StakeKind Kind, string Note)>();
            double Sta(StationTrack t, Pt2 p, double approx)
            {
                double? r = refine?.Invoke(t.Name, p);
                return r.HasValue && Math.Abs(r.Value - approx) < 2.0 ? r.Value : approx;
            }

            if (options.AutoIntersections)
            {
                for (int i = 0; i < tracks.Count; i++)
                    for (int j = i + 1; j < tracks.Count; j++)
                    {
                        var a = tracks[i]; var b = tracks[j];
                        if (!wanted.Contains(a.Name) && !wanted.Contains(b.Name)) continue;
                        var found = a.Cross(b).Select(c => (c.StationA, c.StationB, c.Point)).ToList();
                        // Nút chữ T: đầu/cuối tuyến chạm (gần) tim tuyến kia nhưng không cắt qua
                        void Touch(StationTrack end, StationTrack line, bool endIsA)
                        {
                            foreach (var (sta, p) in new[] { (end.StartStation, end.Start), (end.EndStation, end.End) })
                            {
                                var pr = line.Project(p);
                                if (!pr.HasValue || pr.Value.Distance > EndTolerance) continue;
                                // Hai tuyến nối đuôi (đầu/cuối chạm đầu/cuối): không phải nút giao
                                if (Dist(p, line.Start) <= EndTolerance || Dist(p, line.End) <= EndTolerance) continue;
                                double sa = endIsA ? sta : pr.Value.Station, sb = endIsA ? pr.Value.Station : sta;
                                if (found.Any(f => Math.Abs(f.StationA - sa) < EndTolerance + 0.5 && Math.Abs(f.StationB - sb) < EndTolerance + 0.5)) continue;
                                found.Add((sa, sb, p));
                            }
                        }
                        Touch(a, b, true);
                        Touch(b, a, false);
                        foreach (var f in found)
                        {
                            if (wanted.Contains(a.Name)) hits.Add((a.Name, Sta(a, f.Point, f.StationA), StakeKind.NutGiao, "giao " + b.Name));
                            if (wanted.Contains(b.Name)) hits.Add((b.Name, Sta(b, f.Point, f.StationB), StakeKind.NutGiao, "giao " + a.Name));
                        }
                    }
            }

            if (options.AutoCurbReturns && arcs != null)
            {
                double max = options.JunctionMaxOffset > 0 ? options.JunctionMaxOffset : 30;
                int skipped = 0;
                foreach (var arc in arcs)
                {
                    var s = Nearest(tracks, arc.Start, max);
                    var e = Nearest(tracks, arc.End, max);
                    if (s == null || e == null || string.Equals(s.Value.Track.Name, e.Value.Track.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        skipped++;
                        continue;
                    }
                    foreach (var (end, pr) in new[] { (arc.Start, s.Value), (arc.End, e.Value) })
                    {
                        if (!wanted.Contains(pr.Track.Name)) continue;
                        // Chân vuông góc trên tim tuyến: lý trình cọc
                        hits.Add((pr.Track.Name, Sta(pr.Track, end, pr.Station), StakeKind.BoVia,
                                  "bó vỉa " + (pr.Offset >= 0 ? "trái" : "phải") + (arc.Source.Length > 0 ? " (" + arc.Source + ")" : string.Empty)));
                    }
                }
                if (skipped > 0) notes.Add(skipped + " cung bó vỉa không nối hai tuyến khác nhau (hoặc quá xa tim tuyến): bỏ.");
            }

            // Gộp trùng, đánh số theo lý trình trên từng tuyến
            var result = new List<ExtraStake>();
            foreach (var g in hits.GroupBy(h => h.Al, StringComparer.OrdinalIgnoreCase))
                foreach (var kind in new[] { StakeKind.NutGiao, StakeKind.BoVia })
                {
                    var list = new List<(double Sta, List<string> Notes)>();
                    foreach (var h in g.Where(h => h.Kind == kind).OrderBy(h => h.Sta))
                    {
                        if (list.Count > 0 && h.Sta - list[list.Count - 1].Sta <= DuplicateTolerance)
                        {
                            if (!list[list.Count - 1].Notes.Contains(h.Note)) list[list.Count - 1].Notes.Add(h.Note);
                        }
                        else list.Add((h.Sta, new List<string> { h.Note }));
                    }
                    string prefix = kind == StakeKind.NutGiao ? (options.IntersectionPrefix ?? "NG") : (options.CurbPrefix ?? "BV");
                    for (int k = 0; k < list.Count; k++)
                        result.Add(new ExtraStake
                        {
                            AlignmentName = g.Key, Station = Math.Round(list[k].Sta, 4), Kind = kind,
                            Name = prefix + (k + 1).ToString(CultureInfo.InvariantCulture), Note = string.Join("; ", list[k].Notes),
                        });
                }
            return result.OrderBy(r => r.AlignmentName, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Station).ToList();
        }

        private static double Dist(Pt2 a, Pt2 b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

        private static (StationTrack Track, double Station, double Offset)? Nearest(IReadOnlyList<StationTrack> tracks, Pt2 p, double max)
        {
            (StationTrack, double, double, double)? best = null;
            foreach (var t in tracks)
            {
                var pr = t.Project(p);
                if (!pr.HasValue || pr.Value.Distance > max) continue;
                // Chân vuông góc phải nằm trong tuyến (không phải điểm đầu/cuối bị kẹp khi điểm nằm ngoài phạm vi)
                bool clamped = (pr.Value.Station <= t.StartStation + 1e-6 || pr.Value.Station >= t.EndStation - 1e-6) && pr.Value.Distance > 0.01;
                if (clamped) continue;
                if (!best.HasValue || pr.Value.Distance < best.Value.Item4) best = (t, pr.Value.Station, pr.Value.Offset, pr.Value.Distance);
            }
            return best.HasValue ? (best.Value.Item1, best.Value.Item2, best.Value.Item3) : ((StationTrack, double, double)?)null;
        }
    }
}
