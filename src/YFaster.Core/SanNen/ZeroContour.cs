using System;
using System.Collections.Generic;
using System.Linq;
using YFaster.Core.Geometry;

namespace YFaster.Core.SanNen
{
    /// <summary>Kết quả dò đường phân cách đào đắp (h = 0) trong một ranh.</summary>
    public sealed class ZeroContourResult
    {
        /// <summary>Các đường h = 0 (đã nối thành polyline, đã cắt theo ranh). Đường kín có điểm đầu trùng điểm cuối.</summary>
        public List<List<Pt2>> Lines { get; } = new List<List<Pt2>>();

        /// <summary>Số nút lưới mịn thiếu cao độ (ngoài mặt): tam giác chứa nút đó bị bỏ qua.</summary>
        public int MissingNodes { get; set; }

        /// <summary>Bước lưới mịn đã dùng (m).</summary>
        public double Step { get; set; }

        public double TotalLength => Lines.Sum(l => Length(l));

        internal static double Length(IReadOnlyList<Pt2> l)
        {
            double s = 0;
            for (int k = 1; k < l.Count; k++) s += Math.Sqrt(Math.Pow(l[k].X - l[k - 1].X, 2) + Math.Pow(l[k].Y - l[k - 1].Y, 2));
            return s;
        }
    }

    /// <summary>
    /// Đường phân cách đào đắp: h = Z thiết kế − Z tự nhiên lấy tại nút lưới mịn (bước <c>step</c>, gốc trùng gốc lưới tính
    /// để cùng phép nội suy), mỗi ô mịn chia 2 tam giác theo đường chéo dưới trái – trên phải như cách Tam giác,
    /// h tuyến tính trên tam giác, dò đoạn h = 0 (marching triangles), cắt theo ranh rồi nối thành polyline.
    /// Tọa độ trong hệ của ranh (hệ cục bộ khi lưới xoay). Nút h = 0 tính vào phía đắp (như phần tính khối lượng).
    /// </summary>
    public static class ZeroContour
    {
        public static ZeroContourResult Trace(IReadOnlyList<Pt2> boundary, double step, double originX, double originY,
                                              ElevationSampler existing, ElevationSampler design, int maxNodes = 1_000_000)
        {
            if (boundary == null || boundary.Count < 3) throw new ArgumentException("Ranh cần ít nhất 3 đỉnh.", nameof(boundary));
            if (!(step > 0)) throw new ArgumentOutOfRangeException(nameof(step), "Bước lưới mịn phải > 0.");
            if (existing == null) throw new ArgumentNullException(nameof(existing));
            if (design == null) throw new ArgumentNullException(nameof(design));

            var poly = boundary.ToList();
            double minX = poly.Min(p => p.X), maxX = poly.Max(p => p.X), minY = poly.Min(p => p.Y), maxY = poly.Max(p => p.Y);
            int i0 = (int)Math.Floor(((minX - originX) / step) + 1e-9), i1 = (int)Math.Ceiling(((maxX - originX) / step) - 1e-9);
            int j0 = (int)Math.Floor(((minY - originY) / step) + 1e-9), j1 = (int)Math.Ceiling(((maxY - originY) / step) - 1e-9);
            long n = (long)(i1 - i0 + 1) * (j1 - j0 + 1);
            if (n > maxNodes)
                throw new ArgumentException("Lưới mịn quá dày (" + n + " nút, tối đa " + maxNodes + "). Tăng bước lưới mịn.");

            var res = new ZeroContourResult { Step = step };
            int nx = i1 - i0 + 1, ny = j1 - j0 + 1;
            var h = new double?[nx, ny];
            // Chỉ lấy cao độ ở nút thuộc ô mịn chạm ranh (bỏ phần hình bao ngoài ranh: đỡ gọi Civil 3D).
            // Ô có cạnh ranh đi qua (theo hình bao từng cạnh) thì cắt chính xác; ô khác xét tâm ô theo quét hàng.
            var need = new bool[nx, ny];
            var edgeCell = new bool[nx, ny];
            for (int k = 0, m = poly.Count - 1; k < poly.Count; m = k++)
            {
                Pt2 p = poly[m], q = poly[k];
                int ea = Math.Max(0, (int)Math.Floor(((Math.Min(p.X, q.X) - originX) / step) - i0) - 1);
                int eb = Math.Min(nx - 2, (int)Math.Floor(((Math.Max(p.X, q.X) - originX) / step) - i0) + 1);
                int fa = Math.Max(0, (int)Math.Floor(((Math.Min(p.Y, q.Y) - originY) / step) - j0) - 1);
                int fb = Math.Min(ny - 2, (int)Math.Floor(((Math.Max(p.Y, q.Y) - originY) / step) - j0) + 1);
                for (int i = ea; i <= eb; i++)
                    for (int j = fa; j <= fb; j++) edgeCell[i, j] = true;
            }
            for (int j = 0; j < ny - 1; j++)
            {
                double yc = originY + ((j0 + j + 0.5) * step);
                var xs = new List<double>();
                for (int k = 0, m = poly.Count - 1; k < poly.Count; m = k++)
                {
                    Pt2 p = poly[m], q = poly[k];
                    if ((p.Y > yc) == (q.Y > yc)) continue;
                    xs.Add(p.X + ((yc - p.Y) / (q.Y - p.Y) * (q.X - p.X)));
                }
                xs.Sort();
                for (int i = 0; i < nx - 1; i++)
                {
                    bool inside;
                    if (edgeCell[i, j])
                    {
                        inside = Polygon2D.ClipByConvex(poly, Square(originX, originY, step, i0 + i, j0 + j)).Count >= 3;
                    }
                    else
                    {
                        double xc = originX + ((i0 + i + 0.5) * step);
                        int c = 0;
                        while (c < xs.Count && xs[c] < xc) c++;
                        inside = (c % 2) == 1;
                    }
                    if (inside) need[i, j] = need[i + 1, j] = need[i, j + 1] = need[i + 1, j + 1] = true;
                }
            }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    if (!need[i, j]) continue;
                    double x = originX + ((i0 + i) * step), y = originY + ((j0 + j) * step);
                    double? ze = existing(x, y), zd = design(x, y);
                    h[i, j] = ze.HasValue && zd.HasValue ? zd - ze : null;
                    if (!h[i, j].HasValue) res.MissingNodes++;
                }

            var segs = new List<(Pt2 A, Pt2 B)>();
            for (int i = 0; i < nx - 1; i++)
                for (int j = 0; j < ny - 1; j++)
                {
                    if (!need[i, j]) continue;
                    double x0 = originX + ((i0 + i) * step), y0 = originY + ((j0 + j) * step);
                    var p00 = (new Pt2(x0, y0), h[i, j]);
                    var p10 = (new Pt2(x0 + step, y0), h[i + 1, j]);
                    var p11 = (new Pt2(x0 + step, y0 + step), h[i + 1, j + 1]);
                    var p01 = (new Pt2(x0, y0 + step), h[i, j + 1]);
                    AddTriangle(segs, p00, p10, p11);
                    AddTriangle(segs, p00, p11, p01);
                }

            // Vùng h = 0 dọc cạnh chung: hai tam giác cùng phát một đoạn, bỏ đoạn trùng
            var seen = new HashSet<(long, long, long, long)>();
            var unique = new List<(Pt2 A, Pt2 B)>();
            foreach (var sg in segs)
            {
                var ka = Key(sg.A); var kb = Key(sg.B);
                var key = ka.CompareTo(kb) <= 0 ? (ka.Item1, ka.Item2, kb.Item1, kb.Item2) : (kb.Item1, kb.Item2, ka.Item1, ka.Item2);
                if (seen.Add(key)) unique.Add(sg);
            }
            var clipped = new List<(Pt2 A, Pt2 B)>();
            foreach (var sg in unique) clipped.AddRange(ClipSegment(poly, sg.A, sg.B));
            res.Lines.AddRange(Chain(clipped));
            return res;
        }

        private static (long, long) Key(Pt2 p) => ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6));

        private static Pt2[] Square(double ox, double oy, double a, int i, int j)
        {
            double x0 = ox + (i * a), y0 = oy + (j * a);
            return new[] { new Pt2(x0, y0), new Pt2(x0 + a, y0), new Pt2(x0 + a, y0 + a), new Pt2(x0, y0 + a) };
        }

        /// <summary>Đoạn h = 0 trong tam giác (nếu có). h ≥ 0 coi là phía đắp.</summary>
        private static void AddTriangle(List<(Pt2, Pt2)> segs, (Pt2 P, double? H) a, (Pt2 P, double? H) b, (Pt2 P, double? H) c)
        {
            if (!a.H.HasValue || !b.H.HasValue || !c.H.HasValue) return;
            var v = new[] { (a.P, a.H.Value), (b.P, b.H.Value), (c.P, c.H.Value) };
            var pts = new List<Pt2>(2);
            for (int k = 0; k < 3; k++)
            {
                var (p, hp) = v[k];
                var (q, hq) = v[(k + 1) % 3];
                bool sp = hp >= 0, sq = hq >= 0;
                if (sp == sq) continue;
                double t = hp / (hp - hq);
                pts.Add(new Pt2(p.X + ((q.X - p.X) * t), p.Y + ((q.Y - p.Y) * t)));
            }
            if (pts.Count == 2 && Dist(pts[0], pts[1]) > 1e-9) segs.Add((pts[0], pts[1]));
        }

        /// <summary>Phần đoạn AB nằm trong đa giác (đa giác đơn, lồi hoặc lõm).</summary>
        internal static List<(Pt2 A, Pt2 B)> ClipSegment(IReadOnlyList<Pt2> poly, Pt2 a, Pt2 b)
        {
            var ts = new List<double> { 0, 1 };
            double dx = b.X - a.X, dy = b.Y - a.Y;
            for (int k = 0, m = poly.Count - 1; k < poly.Count; m = k++)
            {
                Pt2 p = poly[m], q = poly[k];
                double ex = q.X - p.X, ey = q.Y - p.Y;
                double den = (dx * ey) - (dy * ex);
                if (Math.Abs(den) < 1e-15) continue;
                double t = (((p.X - a.X) * ey) - ((p.Y - a.Y) * ex)) / den;
                double u = (((p.X - a.X) * dy) - ((p.Y - a.Y) * dx)) / den;
                if (t > 0 && t < 1 && u >= 0 && u <= 1) ts.Add(t);
            }
            ts.Sort();
            var res = new List<(Pt2, Pt2)>();
            for (int k = 1; k < ts.Count; k++)
            {
                double t0 = ts[k - 1], t1 = ts[k];
                if (t1 - t0 < 1e-12) continue;
                double tm = (t0 + t1) / 2;
                if (!Polygon2D.Contains(poly, a.X + (dx * tm), a.Y + (dy * tm))) continue;
                var p0 = new Pt2(a.X + (dx * t0), a.Y + (dy * t0));
                var p1 = new Pt2(a.X + (dx * t1), a.Y + (dy * t1));
                if (res.Count > 0 && Dist(res[res.Count - 1].Item2, p0) < 1e-9) res[res.Count - 1] = (res[res.Count - 1].Item1, p1);
                else res.Add((p0, p1));
            }
            return res;
        }

        /// <summary>Nối các đoạn có chung đầu mút thành polyline (dung sai 1e-6).</summary>
        internal static List<List<Pt2>> Chain(List<(Pt2 A, Pt2 B)> segs)
        {
            static (long, long) K(Pt2 p) => ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6));
            var adj = new Dictionary<(long, long), List<int>>();
            void Add((long, long) key, int idx)
            {
                if (!adj.TryGetValue(key, out var l)) adj[key] = l = new List<int>(2);
                l.Add(idx);
            }
            for (int k = 0; k < segs.Count; k++) { Add(K(segs[k].A), k); Add(K(segs[k].B), k); }
            var used = new bool[segs.Count];

            List<Pt2> Walk(int start, bool fromA)
            {
                var line = new List<Pt2>();
                int cur = start;
                Pt2 tail = fromA ? segs[cur].A : segs[cur].B, head = fromA ? segs[cur].B : segs[cur].A;
                line.Add(tail);
                line.Add(head);
                used[cur] = true;
                while (true)
                {
                    int next = -1;
                    foreach (int idx in adj[K(head)]) if (!used[idx]) { next = idx; break; }
                    if (next < 0) break;
                    used[next] = true;
                    head = K(segs[next].A) == K(head) ? segs[next].B : segs[next].A;
                    line.Add(head);
                }
                return line;
            }

            var lines = new List<List<Pt2>>();
            // Bắt đầu từ đầu mút tự do (bậc 1) để đường hở không bị cắt đôi
            for (int k = 0; k < segs.Count; k++)
            {
                if (used[k]) continue;
                bool aFree = adj[K(segs[k].A)].Count(i => !used[i]) == 1;
                bool bFree = adj[K(segs[k].B)].Count(i => !used[i]) == 1;
                if (!aFree && !bFree) continue;
                lines.Add(Walk(k, aFree));
            }
            for (int k = 0; k < segs.Count; k++) if (!used[k]) lines.Add(Walk(k, true)); // còn lại là vòng kín
            return lines.Select(Simplify).Where(l => l.Count >= 2 && ResultLength(l) > 1e-6).ToList();
        }

        /// <summary>Bỏ điểm thẳng hàng (các đoạn cùng phương nối nhau).</summary>
        private static List<Pt2> Simplify(List<Pt2> l)
        {
            if (l.Count < 3) return l;
            var r = new List<Pt2> { l[0] };
            for (int k = 1; k < l.Count - 1; k++)
            {
                Pt2 a = r[r.Count - 1], b = l[k], c = l[k + 1];
                double cross = ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
                double dot = ((b.X - a.X) * (c.X - b.X)) + ((b.Y - a.Y) * (c.Y - b.Y));
                if (Math.Abs(cross) > 1e-9 * Math.Max(1, Dist(a, c)) || dot <= 0) r.Add(b); // giữ điểm quay đầu
            }
            r.Add(l[l.Count - 1]);
            return r;
        }

        private static double ResultLength(List<Pt2> l) => ZeroContourResult.Length(l);

        private static double Dist(Pt2 a, Pt2 b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
    }
}
