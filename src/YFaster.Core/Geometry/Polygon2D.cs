using System;
using System.Collections.Generic;

namespace YFaster.Core.Geometry
{
    /// <summary>Điểm phẳng (X = Đông/Easting, Y = Bắc/Northing theo trục bản vẽ AutoCAD).</summary>
    public struct Pt2
    {
        public Pt2(double x, double y) { X = x; Y = y; }
        public double X { get; }
        public double Y { get; }
        public override string ToString() => X + "," + Y;
    }

    /// <summary>Hình học đa giác phẳng dùng cho lưới san nền.</summary>
    public static class Polygon2D
    {
        /// <summary>Diện tích có dấu (dương = ngược chiều kim đồng hồ).</summary>
        public static double SignedArea(IReadOnlyList<Pt2> poly)
        {
            if (poly == null || poly.Count < 3) return 0;
            double s = 0;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                s += (poly[j].X * poly[i].Y) - (poly[i].X * poly[j].Y);
            return s / 2;
        }

        public static double Area(IReadOnlyList<Pt2> poly) => Math.Abs(SignedArea(poly));

        /// <summary>Điểm nằm trong đa giác (ray casting; điểm trên biên có thể trả về bất kỳ).</summary>
        public static bool Contains(IReadOnlyList<Pt2> poly, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if (((poly[i].Y > y) != (poly[j].Y > y))
                    && (x < ((poly[j].X - poly[i].X) * (y - poly[i].Y) / (poly[j].Y - poly[i].Y)) + poly[i].X))
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>
        /// Cắt đa giác bất kỳ (subject, có thể lõm) bằng đa giác LỒI (clip) theo Sutherland–Hodgman.
        /// Với subject lõm, kết quả có thể có cạnh suy biến chồng lên nhau nhưng diện tích vẫn đúng.
        /// </summary>
        public static List<Pt2> ClipByConvex(IReadOnlyList<Pt2> subject, IReadOnlyList<Pt2> convexClip)
        {
            var output = new List<Pt2>(subject);
            if (output.Count < 3 || convexClip.Count < 3) return new List<Pt2>();
            // Chuẩn hóa clip ngược chiều kim đồng hồ để "bên trong" là bên trái cạnh
            var clip = new List<Pt2>(convexClip);
            if (SignedArea(clip) < 0) clip.Reverse();

            for (int e = 0; e < clip.Count && output.Count > 0; e++)
            {
                Pt2 a = clip[e], b = clip[(e + 1) % clip.Count];
                var input = output;
                output = new List<Pt2>(input.Count + 4);
                for (int i = 0; i < input.Count; i++)
                {
                    Pt2 cur = input[i], prev = input[(i + input.Count - 1) % input.Count];
                    bool curIn = Side(a, b, cur) >= 0, prevIn = Side(a, b, prev) >= 0;
                    if (curIn)
                    {
                        if (!prevIn) output.Add(Intersect(prev, cur, a, b));
                        output.Add(cur);
                    }
                    else if (prevIn)
                    {
                        output.Add(Intersect(prev, cur, a, b));
                    }
                }
            }
            return output.Count >= 3 ? output : new List<Pt2>();
        }

        private static double Side(Pt2 a, Pt2 b, Pt2 p) => ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));

        private static Pt2 Intersect(Pt2 p1, Pt2 p2, Pt2 a, Pt2 b)
        {
            double s1 = Side(a, b, p1), s2 = Side(a, b, p2);
            double t = s1 / (s1 - s2);
            return new Pt2(p1.X + (t * (p2.X - p1.X)), p1.Y + (t * (p2.Y - p1.Y)));
        }

        /// <summary>Bỏ đỉnh trùng liên tiếp và đỉnh cuối trùng đỉnh đầu (polyline khép kín vẽ trùng điểm).</summary>
        public static List<Pt2> Normalize(IEnumerable<Pt2> pts, double tol = 1e-9)
        {
            var list = new List<Pt2>();
            foreach (var p in pts)
            {
                if (list.Count > 0 && Near(list[list.Count - 1], p, tol)) continue;
                list.Add(p);
            }
            while (list.Count > 1 && Near(list[0], list[list.Count - 1], tol)) list.RemoveAt(list.Count - 1);
            return list;
        }

        private static bool Near(Pt2 a, Pt2 b, double tol) => Math.Abs(a.X - b.X) <= tol && Math.Abs(a.Y - b.Y) <= tol;

        /// <summary>Trọng tâm diện tích; đa giác suy biến thì trả trung bình đỉnh.</summary>
        public static Pt2 Centroid(IReadOnlyList<Pt2> poly)
        {
            if (poly == null || poly.Count == 0) throw new ArgumentException("Đa giác rỗng.", nameof(poly));
            double a = SignedArea(poly);
            if (Math.Abs(a) < 1e-12)
            {
                double sx = 0, sy = 0;
                foreach (var p in poly) { sx += p.X; sy += p.Y; }
                return new Pt2(sx / poly.Count, sy / poly.Count);
            }
            double cx = 0, cy = 0;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                double f = (poly[j].X * poly[i].Y) - (poly[i].X * poly[j].Y);
                cx += (poly[j].X + poly[i].X) * f;
                cy += (poly[j].Y + poly[i].Y) * f;
            }
            return new Pt2(cx / (6 * a), cy / (6 * a));
        }

        /// <summary>
        /// Điểm đặt nhãn nằm trong đa giác: trọng tâm nếu nằm trong, nếu không thì trung điểm
        /// đoạn cắt ngang dài nhất qua tung độ trọng tâm (đa giác lõm, ô lẻ hình chữ L).
        /// </summary>
        public static Pt2 LabelPoint(IReadOnlyList<Pt2> poly)
        {
            var c = Centroid(poly);
            if (poly.Count < 3 || Contains(poly, c.X, c.Y)) return c;
            var xs = new List<double>();
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if ((poly[i].Y > c.Y) != (poly[j].Y > c.Y))
                    xs.Add(poly[i].X + ((c.Y - poly[i].Y) * (poly[j].X - poly[i].X) / (poly[j].Y - poly[i].Y)));
            }
            xs.Sort();
            double best = -1, bx = c.X;
            for (int k = 0; k + 1 < xs.Count; k += 2)
            {
                double w = xs[k + 1] - xs[k];
                if (w > best) { best = w; bx = (xs[k] + xs[k + 1]) / 2; }
            }
            return new Pt2(bx, c.Y);
        }

        /// <summary>Bao lồi (Andrew monotone chain), ngược chiều kim đồng hồ, không lặp điểm đầu.</summary>
        public static List<Pt2> ConvexHull(IEnumerable<Pt2> points)
        {
            var pts = new List<Pt2>(points);
            pts.Sort((p, q) => p.X != q.X ? p.X.CompareTo(q.X) : p.Y.CompareTo(q.Y));
            if (pts.Count < 3) return pts;
            double Cross(Pt2 o, Pt2 a, Pt2 b) => ((a.X - o.X) * (b.Y - o.Y)) - ((a.Y - o.Y) * (b.X - o.X));
            var hull = new Pt2[2 * pts.Count];
            int k = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                while (k >= 2 && Cross(hull[k - 2], hull[k - 1], pts[i]) <= 0) k--;
                hull[k++] = pts[i];
            }
            for (int i = pts.Count - 2, t = k + 1; i >= 0; i--)
            {
                while (k >= t && Cross(hull[k - 2], hull[k - 1], pts[i]) <= 0) k--;
                hull[k++] = pts[i];
            }
            var res = new List<Pt2>(k - 1);
            for (int i = 0; i < k - 1; i++) res.Add(hull[i]);
            return res;
        }
    }
}
