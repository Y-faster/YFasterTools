using System;
using System.Collections.Generic;
using System.Linq;

namespace YFaster.Core.Geometry
{
    /// <summary>
    /// Hệ tọa độ lưới xoay: gốc (BaseX, BaseY) trong bản vẽ, trục u của lưới quay một góc AngleDeg
    /// (ngược chiều kim đồng hồ, độ) so với trục x bản vẽ. Hệ lưới: u = dọc hàng (cột tăng), v = dọc cột (hàng lên).
    /// </summary>
    public sealed class GridFrame
    {
        private readonly double _cos, _sin;

        public GridFrame(double baseX, double baseY, double angleDeg)
        {
            BaseX = baseX;
            BaseY = baseY;
            AngleDeg = NormalizeAngle(angleDeg);
            double r = AngleDeg * Math.PI / 180.0;
            _cos = Math.Cos(r);
            _sin = Math.Sin(r);
        }

        public double BaseX { get; }
        public double BaseY { get; }
        public double AngleDeg { get; }
        public bool IsIdentity => BaseX == 0 && BaseY == 0 && AngleDeg == 0;

        /// <summary>Bản vẽ → hệ lưới.</summary>
        public Pt2 ToLocal(double x, double y)
        {
            double dx = x - BaseX, dy = y - BaseY;
            return new Pt2((dx * _cos) + (dy * _sin), (-dx * _sin) + (dy * _cos));
        }

        public Pt2 ToLocal(Pt2 p) => ToLocal(p.X, p.Y);

        /// <summary>Hệ lưới → bản vẽ.</summary>
        public Pt2 ToWorld(double u, double v)
            => new Pt2(BaseX + (u * _cos) - (v * _sin), BaseY + (u * _sin) + (v * _cos));

        public Pt2 ToWorld(Pt2 p) => ToWorld(p.X, p.Y);

        public List<Pt2> ToLocal(IEnumerable<Pt2> pts) => pts.Select(ToLocal).ToList();

        /// <summary>Góc đưa về [0, 360).</summary>
        public static double NormalizeAngle(double deg)
        {
            if (double.IsNaN(deg) || double.IsInfinity(deg)) throw new ArgumentOutOfRangeException(nameof(deg), "Góc không hợp lệ.");
            double a = deg % 360.0;
            if (a < 0) a += 360.0;
            if (Math.Abs(a - 360.0) < 1e-12) a = 0;
            return a;
        }

        /// <summary>
        /// Góc (độ, trong [0, 90)) của hình chữ nhật bao nhỏ nhất (xoay theo một cạnh bao lồi).
        /// Dùng làm góc lưới tự động: lưới song song cạnh dài nhất của lô thường cho ít ô lẻ nhất.
        /// </summary>
        public static double MinAreaRectangleAngle(IEnumerable<Pt2> points)
        {
            var hull = Polygon2D.ConvexHull(points);
            if (hull.Count < 3) return 0;
            double bestArea = double.MaxValue, bestAngle = 0;
            for (int i = 0; i < hull.Count; i++)
            {
                var p = hull[i];
                var q = hull[(i + 1) % hull.Count];
                double ex = q.X - p.X, ey = q.Y - p.Y;
                double len = Math.Sqrt((ex * ex) + (ey * ey));
                if (len < 1e-12) continue;
                double ux = ex / len, uy = ey / len;
                double minU = double.MaxValue, maxU = double.MinValue, minV = double.MaxValue, maxV = double.MinValue;
                foreach (var h in hull)
                {
                    double u = (h.X * ux) + (h.Y * uy), v = (-h.X * uy) + (h.Y * ux);
                    if (u < minU) minU = u;
                    if (u > maxU) maxU = u;
                    if (v < minV) minV = v;
                    if (v > maxV) maxV = v;
                }
                double area = (maxU - minU) * (maxV - minV);
                double ang = Math.Atan2(uy, ux) * 180.0 / Math.PI;
                ang = NormalizeAngle(ang) % 90.0;
                if (Math.Abs(ang - 90.0) < 1e-9) ang = 0;
                // Ưu tiên diện tích nhỏ hơn; bằng nhau thì góc nhỏ hơn (ổn định, 0 cho hình chữ nhật thẳng)
                if (area < bestArea - (1e-9 * Math.Max(1, bestArea)) || (Math.Abs(area - bestArea) <= 1e-9 * Math.Max(1, bestArea) && ang < bestAngle))
                {
                    bestArea = area;
                    bestAngle = ang;
                }
            }
            return Math.Round(bestAngle, 9);
        }

        /// <summary>
        /// Khung lưới cho tập ranh: gốc = góc dưới trái của hình bao các ranh trong hệ đã xoay,
        /// nên nút lưới đầu tiên trùng góc hình bao.
        /// </summary>
        public static GridFrame Fit(IEnumerable<Pt2> points, double angleDeg)
        {
            var pts = points as IList<Pt2> ?? points.ToList();
            if (pts.Count == 0) throw new ArgumentException("Không có điểm ranh.", nameof(points));
            var tmp = new GridFrame(0, 0, angleDeg);
            var loc = pts.Select(tmp.ToLocal).ToList();
            var corner = tmp.ToWorld(loc.Min(p => p.X), loc.Min(p => p.Y));
            return new GridFrame(corner.X, corner.Y, angleDeg);
        }
    }
}
