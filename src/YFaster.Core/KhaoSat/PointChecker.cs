using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace YFaster.Core.KhaoSat
{
    public enum PointIssueKind
    {
        /// <summary>Hai điểm cùng tên.</summary>
        TrungTen = 0,
        /// <summary>Hai điểm trùng vị trí (trong dung sai) và cùng cao độ: điểm thừa.</summary>
        TrungViTri = 1,
        /// <summary>Trùng vị trí nhưng khác cao độ: mâu thuẫn, dựng mặt sẽ sai.</summary>
        TrungViTriKhacCao = 2,
        /// <summary>Cao độ ngoài khoảng [ZMin, ZMax] người dùng đặt.</summary>
        NgoaiKhoangCao = 3,
        /// <summary>Cao độ lệch nhiều so với trung vị các điểm lân cận (nghi đo/ghi sai).</summary>
        DotBien = 4,
        /// <summary>Cao độ = 0 hoặc giá trị trống thường gặp (-999, -9999).</summary>
        CaoDoTrong = 5,
    }

    public enum IssueSeverity { CanhBao = 0, Loi = 1 }

    [Description("Tham số soát điểm đo (YT_KS_SOATDIEM).")]
    public sealed class PointCheckOptions
    {
        [Description("Dung sai trùng vị trí trên mặt bằng (m). Mặc định 0.01.")]
        public double DuplicateTolerance { get; set; } = 0.01;
        [Description("Hai điểm trùng vị trí được coi là khác cao độ khi chênh hơn giá trị này (m). Mặc định 0.005.")]
        public double DuplicateZTolerance { get; set; } = 0.005;
        [Description("Cao độ nhỏ nhất hợp lý (m). Bỏ trống = không kiểm.")]
        public double? ZMin { get; set; }
        [Description("Cao độ lớn nhất hợp lý (m). Bỏ trống = không kiểm.")]
        public double? ZMax { get; set; }
        [Description("Ngưỡng đột biến: |Z - trung vị Z lân cận| lớn hơn giá trị này (m) thì cảnh báo. Bỏ trống = không kiểm. "
                     + "Là tham số kiểm tra dữ liệu, không phải ngưỡng tiêu chuẩn: chọn theo địa hình (đồng bằng nhỏ, đồi núi lớn).")]
        public double? SpikeThreshold { get; set; } = 1.0;
        [Description("Số điểm lân cận gần nhất dùng tính trung vị. Mặc định 8.")]
        public int SpikeNeighbors { get; set; } = 8;
        [Description("Chỉ xét lân cận trong bán kính này (m). Bỏ trống = không giới hạn.")]
        public double? SpikeRadius { get; set; }
        [Description("Coi Z = 0 và Z <= -999 là cao độ trống. Mặc định true.")]
        public bool FlagEmptyElevation { get; set; } = true;
    }

    [Description("Một lỗi/cảnh báo của điểm đo.")]
    public sealed class PointIssue
    {
        public PointIssueKind Kind { get; set; }
        public IssueSeverity Severity { get; set; }
        [Description("Tên điểm có vấn đề.")] public string PointName { get; set; } = string.Empty;
        [Description("Số dòng trong tệp nguồn (0 nếu lấy từ bản vẽ).")] public int Line { get; set; }
        public double Northing { get; set; }
        public double Easting { get; set; }
        public double Elevation { get; set; }
        [Description("Điểm liên quan (điểm trùng...).")] public string RelatedPoint { get; set; } = string.Empty;
        [Description("Giá trị đối chiếu: trung vị lân cận, khoảng cách...")] public double? Reference { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    [Description("Kết quả soát điểm đo.")]
    public sealed class PointCheckResult
    {
        public int PointCount { get; set; }
        public List<PointIssue> Issues { get; set; } = new List<PointIssue>();
        public int ErrorCount { get; set; }
        public int WarningCount { get; set; }
        public double MinElevation { get; set; }
        public double MaxElevation { get; set; }
        [Description("Khoảng cách trung vị tới điểm gần nhất (m): mật độ điểm đo.")] public double MedianSpacing { get; set; }
    }

    /// <summary>Soát điểm đo trước khi dựng mặt: trùng tên, trùng vị trí, cao độ trống/ngoài khoảng/đột biến.</summary>
    public static class PointChecker
    {
        public static PointCheckResult Check(IReadOnlyList<SurveyPoint> points, PointCheckOptions? options)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));
            var o = options ?? new PointCheckOptions();
            var res = new PointCheckResult { PointCount = points.Count };
            if (points.Count == 0) return res;

            res.MinElevation = points.Min(p => p.Elevation);
            res.MaxElevation = points.Max(p => p.Elevation);

            // 1) Trùng tên
            foreach (var g in points.GroupBy(p => p.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                var first = g.First();
                foreach (var p in g.Skip(1))
                    res.Issues.Add(Make(PointIssueKind.TrungTen, IssueSeverity.Loi, p, first.Name, null,
                        "Trùng tên với điểm ở dòng " + first.Line + "."));
            }

            var index = new SpatialIndex(points);
            res.MedianSpacing = index.MedianNearestSpacing();

            // 2) Trùng vị trí
            double tol = Math.Max(0, o.DuplicateTolerance);
            var reported = new HashSet<long>();
            for (int i = 0; i < points.Count; i++)
            {
                foreach (int j in index.Within(points[i].Easting, points[i].Northing, tol))
                {
                    if (j <= i) continue;
                    long key = ((long)i << 32) | (uint)j;
                    if (!reported.Add(key)) continue;
                    var a = points[i];
                    var b = points[j];
                    double dz = Math.Abs(a.Elevation - b.Elevation);
                    bool diffZ = dz > o.DuplicateZTolerance;
                    res.Issues.Add(Make(diffZ ? PointIssueKind.TrungViTriKhacCao : PointIssueKind.TrungViTri,
                        diffZ ? IssueSeverity.Loi : IssueSeverity.CanhBao, b, a.Name, a.Elevation,
                        diffZ ? "Trùng vị trí với " + a.Name + " nhưng chênh cao " + F(dz) + " m."
                              : "Trùng vị trí và cao độ với " + a.Name + " (điểm thừa)."));
                }
            }

            // 3) Cao độ trống / ngoài khoảng
            var empty = new HashSet<int>();
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (o.FlagEmptyElevation && (p.Elevation == 0 || p.Elevation <= -999))
                {
                    empty.Add(i);
                    res.Issues.Add(Make(PointIssueKind.CaoDoTrong, IssueSeverity.Loi, p, string.Empty, null,
                        "Cao độ " + F(p.Elevation) + " nghi là giá trị trống."));
                    continue;
                }
                if ((o.ZMin.HasValue && p.Elevation < o.ZMin.Value) || (o.ZMax.HasValue && p.Elevation > o.ZMax.Value))
                {
                    res.Issues.Add(Make(PointIssueKind.NgoaiKhoangCao, IssueSeverity.Loi, p, string.Empty, null,
                        "Cao độ " + F(p.Elevation) + " ngoài khoảng [" + (o.ZMin.HasValue ? F(o.ZMin.Value) : "-") + "; "
                        + (o.ZMax.HasValue ? F(o.ZMax.Value) : "-") + "]."));
                }
            }

            // 4) Đột biến so với lân cận (bỏ qua điểm cao độ trống khi tính trung vị)
            if (o.SpikeThreshold.HasValue && o.SpikeThreshold.Value > 0 && points.Count >= 4)
            {
                int k = Math.Max(3, o.SpikeNeighbors);
                for (int i = 0; i < points.Count; i++)
                {
                    if (empty.Contains(i)) continue;
                    var p = points[i];
                    var nb = index.Nearest(p.Easting, p.Northing, k, o.SpikeRadius, j => j != i && !empty.Contains(j)
                                           && Dist(points[j], p) > tol);
                    if (nb.Count < 3) continue;
                    // Mặt tham chiếu: mặt phẳng bình phương tối thiểu qua các điểm lân cận (đúng cả trên sườn dốc);
                    // không giải được (lân cận thẳng hàng) thì dùng trung vị.
                    double reference = PlaneAt(points, nb, p.Easting, p.Northing) ?? Median(nb.Select(j => points[j].Elevation).ToList());
                    double dev = p.Elevation - reference;
                    if (Math.Abs(dev) > o.SpikeThreshold.Value)
                    {
                        res.Issues.Add(Make(PointIssueKind.DotBien, IssueSeverity.CanhBao, p, string.Empty, reference,
                            "Lệch " + (dev > 0 ? "+" : "") + F(dev) + " m so với mặt nội suy từ " + nb.Count + " điểm lân cận (" + F(reference) + ")."));
                    }
                }
            }

            res.Issues = res.Issues.OrderByDescending(x => x.Severity).ThenBy(x => x.Line).ThenBy(x => x.Kind).ToList();
            res.ErrorCount = res.Issues.Count(x => x.Severity == IssueSeverity.Loi);
            res.WarningCount = res.Issues.Count - res.ErrorCount;
            return res;
        }

        public static string KindText(PointIssueKind k)
        {
            switch (k)
            {
                case PointIssueKind.TrungTen: return "Trùng tên";
                case PointIssueKind.TrungViTri: return "Trùng vị trí";
                case PointIssueKind.TrungViTriKhacCao: return "Trùng vị trí, khác cao độ";
                case PointIssueKind.NgoaiKhoangCao: return "Ngoài khoảng cao độ";
                case PointIssueKind.DotBien: return "Cao độ đột biến";
                case PointIssueKind.CaoDoTrong: return "Cao độ trống";
                default: return k.ToString();
            }
        }

        private static PointIssue Make(PointIssueKind kind, IssueSeverity sev, SurveyPoint p, string related, double? reference, string msg)
            => new PointIssue
            {
                Kind = kind,
                Severity = sev,
                PointName = p.Name,
                Line = p.Line,
                Northing = p.Northing,
                Easting = p.Easting,
                Elevation = p.Elevation,
                RelatedPoint = related ?? string.Empty,
                Reference = reference,
                Message = msg,
            };

        private static double Dist(SurveyPoint a, SurveyPoint b)
        {
            double dx = a.Easting - b.Easting, dy = a.Northing - b.Northing;
            return Math.Sqrt((dx * dx) + (dy * dy));
        }

        /// <summary>
        /// Cao độ tại (x, y) của mặt phẳng z = a + b·dx + c·dy khớp bình phương tối thiểu qua các điểm idx
        /// (tọa độ dời về (x, y) để tránh mất độ chính xác với tọa độ VN2000 lớn). Null nếu suy biến.
        /// </summary>
        internal static double? PlaneAt(IReadOnlyList<SurveyPoint> pts, IReadOnlyList<int> idx, double x, double y)
        {
            if (idx.Count < 3) return null;
            double n = 0, sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0, sz = 0, sxz = 0, syz = 0;
            foreach (int k in idx)
            {
                double dx = pts[k].Easting - x, dy = pts[k].Northing - y, z = pts[k].Elevation;
                n++; sx += dx; sy += dy; sxx += dx * dx; syy += dy * dy; sxy += dx * dy; sz += z; sxz += dx * z; syz += dy * z;
            }
            // Hệ chuẩn [n sx sy; sx sxx sxy; sy sxy syy]·[a b c] = [sz sxz syz]; cần a (giá trị tại điểm xét)
            double det = (n * ((sxx * syy) - (sxy * sxy))) - (sx * ((sx * syy) - (sxy * sy))) + (sy * ((sx * sxy) - (sxx * sy)));
            double scale = Math.Max(1e-12, sxx * syy);
            if (Math.Abs(det) < 1e-9 * scale * n) return null;
            double detA = (sz * ((sxx * syy) - (sxy * sxy))) - (sx * ((sxz * syy) - (sxy * syz))) + (sy * ((sxz * sxy) - (sxx * syz)));
            return detA / det;
        }

        private static double Median(List<double> v)
        {
            v.Sort();
            int n = v.Count;
            return n % 2 == 1 ? v[n / 2] : (v[(n / 2) - 1] + v[n / 2]) / 2;
        }

        private static string F(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>Chỉ mục lưới đều cho tìm điểm lân cận (đủ nhanh cho vài trăm nghìn điểm).</summary>
    internal sealed class SpatialIndex
    {
        private readonly IReadOnlyList<SurveyPoint> _pts;
        private readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
        private readonly double _size, _minX, _minY;
        private readonly long _extent;

        public SpatialIndex(IReadOnlyList<SurveyPoint> pts)
        {
            _pts = pts;
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var p in pts)
            {
                minX = Math.Min(minX, p.Easting); maxX = Math.Max(maxX, p.Easting);
                minY = Math.Min(minY, p.Northing); maxY = Math.Max(maxY, p.Northing);
            }
            _minX = minX; _minY = minY;
            double area = Math.Max((maxX - minX) * (maxY - minY), 1e-6);
            _size = Math.Max(Math.Sqrt(area / Math.Max(1, pts.Count)) * 2, 1e-3);
            _extent = Math.Max(CellX(maxX), CellY(maxY)) + 1;
            for (int i = 0; i < pts.Count; i++)
            {
                long key = Key(CellX(pts[i].Easting), CellY(pts[i].Northing));
                if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new List<int>();
                list.Add(i);
            }
        }

        private long CellX(double x) => (long)Math.Floor((x - _minX) / _size);
        private long CellY(double y) => (long)Math.Floor((y - _minY) / _size);
        private static long Key(long cx, long cy) => (cx << 32) ^ (cy & 0xFFFFFFFF);

        public IEnumerable<int> Within(double x, double y, double r)
        {
            long x0 = CellX(x - r), x1 = CellX(x + r), y0 = CellY(y - r), y1 = CellY(y + r);
            double r2 = r * r;
            for (long cx = x0; cx <= x1; cx++)
                for (long cy = y0; cy <= y1; cy++)
                    if (_cells.TryGetValue(Key(cx, cy), out var list))
                        foreach (int i in list)
                        {
                            double dx = _pts[i].Easting - x, dy = _pts[i].Northing - y;
                            if ((dx * dx) + (dy * dy) <= r2) yield return i;
                        }
        }

        /// <summary>k điểm gần nhất thỏa điều kiện, mở rộng dần theo vòng ô lưới.</summary>
        public List<int> Nearest(double x, double y, int k, double? maxRadius, Func<int, bool> accept)
        {
            long cx = CellX(x), cy = CellY(y);
            var found = new List<KeyValuePair<double, int>>();
            // Vòng xa nhất cần xét: đủ phủ toàn bộ lưới (tính cả điểm truy vấn nằm ngoài lưới) hoặc bán kính tối đa
            long far = _extent + Math.Max(Math.Abs(cx), Math.Abs(cy)) + 1;
            long maxRing = maxRadius.HasValue ? Math.Min(far, (long)Math.Ceiling(maxRadius.Value / _size) + 1) : far;
            for (long ring = 0; ring <= maxRing; ring++)
            {
                foreach (var cell in Ring(cx, cy, ring))
                {
                    if (!_cells.TryGetValue(cell, out var list)) continue;
                    foreach (int i in list)
                    {
                        if (!accept(i)) continue;
                        double dx = _pts[i].Easting - x, dy = _pts[i].Northing - y;
                        double d = Math.Sqrt((dx * dx) + (dy * dy));
                        if (maxRadius.HasValue && d > maxRadius.Value) continue;
                        found.Add(new KeyValuePair<double, int>(d, i));
                    }
                }
                // Đủ k điểm và mọi ô ở vòng sau đều xa hơn điểm thứ k
                if (found.Count >= k)
                {
                    found.Sort((a, b) => a.Key.CompareTo(b.Key));
                    if (found[k - 1].Key <= ring * _size) break;
                }
            }
            found.Sort((a, b) => a.Key.CompareTo(b.Key));
            return found.Take(k).Select(f => f.Value).ToList();
        }

        /// <summary>Các ô nằm đúng trên viền vòng thứ <paramref name="ring"/> quanh (cx, cy).</summary>
        private static IEnumerable<long> Ring(long cx, long cy, long ring)
        {
            if (ring == 0) { yield return Key(cx, cy); yield break; }
            for (long ix = cx - ring; ix <= cx + ring; ix++)
            {
                yield return Key(ix, cy - ring);
                yield return Key(ix, cy + ring);
            }
            for (long iy = cy - ring + 1; iy <= cy + ring - 1; iy++)
            {
                yield return Key(cx - ring, iy);
                yield return Key(cx + ring, iy);
            }
        }

        public double MedianNearestSpacing()
        {
            if (_pts.Count < 2) return 0;
            var d = new List<double>();
            int step = Math.Max(1, _pts.Count / 2000);
            for (int i = 0; i < _pts.Count; i += step)
            {
                var p = _pts[i];
                int self = i;
                var nb = Nearest(p.Easting, p.Northing, 1, null, j => j != self);
                if (nb.Count == 1)
                {
                    double dx = _pts[nb[0]].Easting - p.Easting, dy = _pts[nb[0]].Northing - p.Northing;
                    d.Add(Math.Sqrt((dx * dx) + (dy * dy)));
                }
            }
            if (d.Count == 0) return 0;
            d.Sort();
            return d[d.Count / 2];
        }
    }
}
