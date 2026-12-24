using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using YFaster.Core.Geometry;
using YFaster.Core.GiaoThong;

namespace YFaster.Core.CapDien
{
    /// <summary>Tọa độ bản vẽ (x = Đông, y = Bắc) tại lý trình, cách tim <paramref name="offset"/> m (dương = bên phải).</summary>
    public delegate Pt2 OffsetPointLocator(double station, double offset);

    /// <summary>Tuyến dùng để rải cột. Không phụ thuộc Civil 3D.</summary>
    public sealed class PoleTrack
    {
        public PoleTrack(string name, double startStation, double endStation, IEnumerable<AlignmentSegment> segments, OffsetPointLocator pointAt)
        {
            if (!(endStation > startStation)) throw new ArgumentException("Lý trình đầu, cuối tuyến không hợp lệ.");
            Name = name ?? string.Empty;
            StartStation = startStation;
            EndStation = endStation;
            Segments = (segments ?? Enumerable.Empty<AlignmentSegment>()).Where(s => s != null && s.EndStation > s.StartStation).OrderBy(s => s.StartStation).ToList();
            PointAt = pointAt ?? throw new ArgumentNullException(nameof(pointAt));
        }

        public string Name { get; }
        public double StartStation { get; }
        public double EndStation { get; }
        public IReadOnlyList<AlignmentSegment> Segments { get; }
        public OffsetPointLocator PointAt { get; }

        public bool InCurve(double station) => Segments.Any(s => s.Kind != SegmentKind.Thang && station > s.StartStation && station < s.EndStation);
    }

    /// <summary>Vị trí cột theo tính toán, chưa đặt tên.</summary>
    public sealed class PoleSpot
    {
        public double Station { get; set; }
        /// <summary>Dương = bên phải.</summary>
        public double Offset { get; set; }
        public PoleSide Side { get; set; }
    }

    public sealed class PolePlan
    {
        public List<PoleSpot> Spots { get; } = new List<PoleSpot>();
        public List<PoleInterval> Intervals { get; } = new List<PoleInterval>();
        public List<string> Notes { get; } = new List<string>();
    }

    /// <summary>
    /// Chia vị trí cột theo tuyến. Bước cột đo dọc HÀNG CỘT, không đo trên tim. Bố trí hai bên: hai cột đối xứng cùng lý trình, nên bước tại
    /// từng vị trí lấy theo hàng dài hơn (lưng đường cong) để không hàng nào vượt bước nhập.
    /// </summary>
    public static class PolePlanner
    {
        /// <summary>Bước lấy mẫu dọc tuyến (m) khi đo chiều dài hàng cột.</summary>
        private const double SampleStep = 0.5;

        /// <summary>Sai số phần bước khi đếm cột: đoạn dài đúng bội số bước không bị mất cột cuối vì sai số lấy mẫu.</summary>
        private const double CountTolerance = 1e-4;

        /// <summary>Bước nhỏ nhất chấp nhận (m), chặn nhập nhầm đơn vị.</summary>
        public const double MinSpacing = 1;

        public static void Validate(PoleLayoutInput o)
        {
            if (o == null) throw new ArgumentNullException(nameof(o));
            CheckPattern(o.NamePattern);
            if (o.StartNumber < 0) throw new ArgumentException("Số bắt đầu không được âm.");
            if (!(o.BlockScale > 0)) throw new ArgumentException("Tỉ lệ block phải lớn hơn 0.");
            if (o.Action != PoleAction.RaiCot) return;
            if (!(o.Spacing > 0)) throw new ArgumentException("Chưa nhập bước cột. Bước cột lấy từ kết quả tính chiếu sáng.");
            if (o.Spacing < MinSpacing || (o.CurveSpacing.HasValue && !(o.CurveSpacing.Value >= MinSpacing)))
                throw new ArgumentException("Bước cột phải từ " + MinSpacing.ToString(CultureInfo.CurrentCulture) + " m trở lên.");
            if (!(o.Offset >= 0) || (o.OffsetRight.HasValue && !(o.OffsetRight.Value >= 0)))
                throw new ArgumentException("Khoảng cách từ tim tới hàng cột không được âm; chọn bên trái, phải ở phần bố trí.");
            if (o.BreakAtJunctions && !(o.JunctionGap > 0)) throw new ArgumentException("Nhập khoảng ngắt tại nút giao lớn hơn 0.");
        }

        /// <param name="start">Lý trình đầu đoạn rải; null = đầu tuyến.</param>
        /// <param name="end">Lý trình cuối đoạn rải; null = cuối tuyến.</param>
        /// <param name="junctions">Lý trình các nút giao (chỉ dùng khi BreakAtJunctions).</param>
        public static PolePlan Plan(PoleTrack track, double? start, double? end, IEnumerable<double>? junctions, PoleLayoutInput o)
        {
            if (track == null) throw new ArgumentNullException(nameof(track));
            Validate(o);
            double s0 = Math.Max(track.StartStation, start ?? track.StartStation), s1 = Math.Min(track.EndStation, end ?? track.EndStation);
            if (!(s1 > s0))
                throw new ArgumentException("Tuyến " + track.Name + ": đoạn lý trình rải cột nằm ngoài tuyến hoặc lý trình cuối không lớn hơn lý trình đầu.");

            var plan = new PolePlan();
            bool foldBack = false;
            foreach (var (a, b) in Split(s0, s1, o.BreakAtJunctions ? junctions : null, o.JunctionGap))
                PlanInterval(track, a, b, o, plan, ref foldBack);
            // Tuyến khép kín: cột cuối trùng chỗ cột đầu, từng hàng
            foreach (var row in plan.Spots.GroupBy(s => s.Side).ToList())
            {
                PoleSpot first = row.First(), last = row.Last();
                if (ReferenceEquals(first, last) || Dist(track.PointAt(first.Station, first.Offset), track.PointAt(last.Station, last.Offset)) >= MinSpacing) continue;
                plan.Spots.Remove(last);
                plan.Intervals[plan.Intervals.Count - 1].Count--;
            }
            if (plan.Intervals.Count == 0) plan.Notes.Add("Tuyến " + track.Name + ": khoảng ngắt nút giao phủ hết đoạn rải, không có cột nào.");
            if (foldBack) plan.Notes.Add("Tuyến " + track.Name + ": có chỗ khoảng cách tới tim lớn hơn bán kính cong hoặc tuyến gãy góc, hàng cột bị gập. Kiểm tra các cột tại đó.");
            return plan;
        }

        /// <summary>Các đoạn liên tục sau khi bỏ khoảng ngắt quanh nút giao.</summary>
        internal static List<(double A, double B)> Split(double s0, double s1, IEnumerable<double>? junctions, double gap)
        {
            var list = new List<(double, double)>();
            double at = s0;
            foreach (double j in (junctions ?? Enumerable.Empty<double>()).OrderBy(x => x))
            {
                if (j + gap <= s0 || j - gap >= s1) continue;
                if (j - gap > at + 1e-6) list.Add((at, j - gap));
                at = Math.Max(at, j + gap);
            }
            if (s1 > at + 1e-6) list.Add((at, s1));
            return list;
        }

        private static void PlanInterval(PoleTrack track, double a, double b, PoleLayoutInput o, PolePlan plan, ref bool foldBack)
        {
            double left = -o.Offset, right = o.OffsetRight ?? o.Offset;
            double[] rows;
            switch (o.Arrangement)
            {
                case PoleArrangement.BenTrai: rows = new[] { left }; break;
                case PoleArrangement.BenPhai: rows = new[] { right = o.Offset }; break;
                case PoleArrangement.DaiPhanCach: rows = new[] { 0.0 }; break;
                default: rows = new[] { left, right }; break;
            }

            // Lưới lý trình: mỗi SampleStep và mọi điểm đổi phân đoạn, để bước trong cong bắt đầu đúng tiếp đầu
            var grid = Stations(track, a, b);
            var count = new double[grid.Count];  // số bước tích lũy
            var length = new double[grid.Count]; // chiều dài hàng cột tích lũy
            var prev = rows.Select(r => track.PointAt(grid[0], r)).ToArray();
            var prevC = track.PointAt(grid[0], 0);
            for (int i = 1; i < grid.Count; i++)
            {
                var c = track.PointAt(grid[i], 0);
                double ds = 0;
                for (int k = 0; k < rows.Length; k++)
                {
                    var p = track.PointAt(grid[i], rows[k]);
                    double dx = p.X - prev[k].X, dy = p.Y - prev[k].Y;
                    if ((dx * (c.X - prevC.X)) + (dy * (c.Y - prevC.Y)) < 0) foldBack = true;
                    ds = Math.Max(ds, Math.Sqrt((dx * dx) + (dy * dy)));
                    prev[k] = p;
                }
                prevC = c;
                double spacing = o.CurveSpacing.HasValue && track.InCurve((grid[i - 1] + grid[i]) / 2) ? o.CurveSpacing.Value : o.Spacing;
                length[i] = length[i - 1] + ds;
                count[i] = count[i - 1] + (ds / spacing);
            }

            double total = count[count.Length - 1], rowLength = length[length.Length - 1];
            var targets = new List<double>();
            if (o.Mode == PoleSpacingMode.ChiaDeu)
            {
                // Đoạn quá ngắn (giữa hai nút giao sát nhau): một cột, không đặt hai cột sát nhau
                int n = rowLength < MinSpacing ? 0 : Math.Max(1, (int)Math.Ceiling(total - CountTolerance));
                for (int k = 0; k <= n; k++) targets.Add(n == 0 ? 0 : total * k / n);
                if (n == 1 && total < 0.5)
                    plan.Notes.Add("Tuyến " + track.Name + ": đoạn từ " + StationFormatter.Format(a) + " đến " + StationFormatter.Format(b) + " ngắn, hai cột đầu và cuối chỉ cách nhau "
                                   + rowLength.ToString("0.0", CultureInfo.CurrentCulture) + " m. Bỏ bớt cột nếu cần.");
            }
            else
            {
                int n = (int)Math.Floor(total + CountTolerance);
                for (int k = 0; k <= n; k++) targets.Add(Math.Min(k, total));
            }

            var stations = targets.Select(t => Interpolate(count, grid, t)).ToList();
            double lastLength = Interpolate(count, length, targets[targets.Count - 1]);
            int before = plan.Spots.Count;
            for (int k = 0; k < stations.Count; k++)
            {
                double s = stations[k];
                switch (o.Arrangement)
                {
                    case PoleArrangement.BenTrai: plan.Spots.Add(new PoleSpot { Station = s, Offset = left, Side = PoleSide.Trai }); break;
                    case PoleArrangement.BenPhai: plan.Spots.Add(new PoleSpot { Station = s, Offset = right, Side = PoleSide.Phai }); break;
                    case PoleArrangement.DaiPhanCach: plan.Spots.Add(new PoleSpot { Station = s, Offset = 0, Side = PoleSide.Giua }); break;
                    case PoleArrangement.HaiBenDoiXung:
                        plan.Spots.Add(new PoleSpot { Station = s, Offset = left, Side = PoleSide.Trai });
                        plan.Spots.Add(new PoleSpot { Station = s, Offset = right, Side = PoleSide.Phai });
                        break;
                    default:
                        plan.Spots.Add(new PoleSpot { Station = s, Offset = left, Side = PoleSide.Trai });
                        if (k + 1 < stations.Count) plan.Spots.Add(new PoleSpot { Station = (s + stations[k + 1]) / 2, Offset = right, Side = PoleSide.Phai });
                        break;
                }
            }
            plan.Intervals.Add(new PoleInterval
            {
                AlignmentName = track.Name, StartStation = a, EndStation = b, Count = plan.Spots.Count - before, RowLength = rowLength,
                ActualSpacing = stations.Count > 1 ? lastLength / (stations.Count - 1) : 0,
                Leftover = Math.Max(0, rowLength - lastLength),
            });
        }

        private static List<double> Stations(PoleTrack track, double a, double b)
        {
            var set = new SortedSet<double> { a, b };
            int n = (int)Math.Ceiling((b - a) / SampleStep);
            for (int i = 1; i < n; i++) set.Add(a + ((b - a) * i / n));
            foreach (var s in track.Segments)
            {
                if (s.StartStation > a && s.StartStation < b) set.Add(s.StartStation);
                if (s.EndStation > a && s.EndStation < b) set.Add(s.EndStation);
            }
            return set.ToList();
        }

        private static double Interpolate(IReadOnlyList<double> xs, IReadOnlyList<double> ys, double x)
        {
            int lo = 0, hi = xs.Count - 1;
            if (x <= xs[0]) return ys[0];
            if (x >= xs[hi]) return ys[hi];
            while (hi - lo > 1)
            {
                int m = (lo + hi) / 2;
                if (xs[m] <= x) lo = m; else hi = m;
            }
            double d = xs[hi] - xs[lo];
            return d <= 0 ? ys[lo] : ys[lo] + ((ys[hi] - ys[lo]) * (x - xs[lo]) / d);
        }

        /// <summary>Chiều dài dọc hàng cột giữa hai lý trình, cách tim <paramref name="offset"/> m.</summary>
        public static double RowLength(PoleTrack track, double a, double b, double offset)
        {
            double s0 = Math.Max(track.StartStation, Math.Min(a, b)), s1 = Math.Min(track.EndStation, Math.Max(a, b));
            if (!(s1 > s0)) return 0;
            double len = 0;
            Pt2? prev = null;
            foreach (double s in Stations(track, s0, s1))
            {
                var p = track.PointAt(s, offset);
                if (prev.HasValue) len += Dist(prev.Value, p);
                prev = p;
            }
            return len;
        }

        /// <summary>Điền khoảng cách tới cột trước cùng tuyến, cùng hàng. Cột nằm ngoài phạm vi tuyến không được tính.</summary>
        public static void FillDistances(IEnumerable<PoleRow> rows, PoleTrack track)
        {
            foreach (var g in rows.Where(r => r.Status != PoleStatus.NgoaiTuyen).GroupBy(r => r.Side))
            {
                PoleRow? prev = null;
                foreach (var r in g.OrderBy(r => r.Station))
                {
                    // Cột dời tay lệch hàng: lấy khoảng cách tới tim trung bình của hai cột
                    r.Distance = prev == null ? (double?)null : RowLength(track, prev.Station, r.Station, (prev.Offset + r.Offset) / 2);
                    prev = r;
                }
            }
        }

        /// <summary>
        /// Bỏ các vị trí mới trùng chỗ với cột được giữ: cột dời tay thay cho vị trí mới gần nhất cùng hàng trong nửa bước;
        /// cột khác chỉ thay khi cách không quá 1 m. Khoảng cách xét cả theo lý trình và theo phương ngang tuyến, để cột đã đưa đi xa
        /// hoặc hàng cột khác cùng bên không chiếm chỗ. Trả số vị trí đã bỏ.
        /// </summary>
        public static int SkipOccupied(PolePlan plan, IEnumerable<(double Station, double Offset, PoleSide Side, bool Moved)> kept, double spacing)
        {
            int n = 0;
            foreach (var k in kept.OrderBy(x => x.Station))
            {
                double limit = k.Moved ? spacing / 2 : 1.0;
                var near = plan.Spots.Where(s => s.Side == k.Side && Math.Abs(s.Station - k.Station) <= limit && Math.Abs(s.Offset - k.Offset) <= limit).OrderBy(s => Math.Abs(s.Station - k.Station)).FirstOrDefault();
                if (near == null) continue;
                plan.Spots.Remove(near);
                n++;
            }
            return n;
        }

        // ---------- tên cột ----------

        private static readonly Regex Token = new Regex(@"\{(tuyen|ben|so)(?::(0+))?\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static void CheckPattern(string? pattern)
        {
            string p = pattern ?? string.Empty;
            if (!Token.Matches(p).Cast<Match>().Any(m => string.Equals(m.Groups[1].Value, "so", StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Mẫu tên cột phải có {so} hoặc {so:00}.");
            string rest = Token.Replace(p, string.Empty);
            if (rest.IndexOf('{') >= 0 || rest.IndexOf('}') >= 0)
                throw new ArgumentException("Mẫu tên cột chỉ dùng {tuyen}, {ben}, {so}, {so:00}.");
        }

        public static string SideCode(PoleSide s) => s == PoleSide.Trai ? "T" : s == PoleSide.Phai ? "P" : "G";

        public static string SideText(PoleSide s) => s == PoleSide.Trai ? "Trái" : s == PoleSide.Phai ? "Phải" : "Giữa";

        public static string FormatName(string pattern, string alignment, PoleSide side, int number)
            => Token.Replace(pattern, m =>
            {
                switch (m.Groups[1].Value.ToLowerInvariant())
                {
                    case "tuyen": return alignment;
                    case "ben": return SideCode(side);
                    default: return number.ToString(m.Groups[2].Success ? m.Groups[2].Value : "0", CultureInfo.InvariantCulture);
                }
            });

        /// <summary>
        /// Đặt tên cột theo lý trình, riêng từng hàng của từng tuyến. <paramref name="renumber"/> = false: cột đã có tên giữ tên,
        /// cột chưa có tên lấy số nhỏ nhất chưa dùng. <paramref name="taken"/>: tên cột ngoài danh sách này trong bản vẽ.
        /// Trùng tên → ArgumentException.
        /// </summary>
        public static void Number(IReadOnlyList<PoleRow> rows, string pattern, int start, bool renumber, IEnumerable<string>? taken = null)
        {
            CheckPattern(pattern);
            var outside = new HashSet<string>(taken ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            if (renumber)
            {
                foreach (var g in Groups(rows))
                {
                    int n = start;
                    foreach (var r in g) r.Name = FormatName(pattern, r.AlignmentName, r.Side, n++);
                }
            }
            else
            {
                var used = new HashSet<string>(outside.Concat(rows.Select(r => r.Name).Where(x => !string.IsNullOrEmpty(x))), StringComparer.OrdinalIgnoreCase);
                foreach (var g in Groups(rows))
                {
                    int n = start;
                    foreach (var r in g.Where(r => string.IsNullOrEmpty(r.Name)))
                    {
                        string name;
                        do name = FormatName(pattern, r.AlignmentName, r.Side, n++); while (used.Contains(name));
                        r.Name = name;
                        used.Add(name);
                    }
                }
            }

            // Chỉ báo lỗi cho tên lệnh vừa đặt; cột cũ trùng tên do người dùng sao chép được liệt kê ở nơi gọi
            if (!renumber) return;
            var dup = rows.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1 || outside.Contains(g.Key)).Select(g => g.Key).ToList();
            if (dup.Count > 0)
                throw new ArgumentException("Tên cột bị trùng: " + string.Join(", ", dup.Take(10)) + (dup.Count > 10 ? "..." : string.Empty)
                                            + ". Thêm {tuyen} và {ben} vào mẫu tên hoặc đổi số bắt đầu.");
        }

        private static IEnumerable<IEnumerable<PoleRow>> Groups(IEnumerable<PoleRow> rows)
            => rows.GroupBy(r => r.AlignmentName.ToUpperInvariant() + "|" + r.Side).Select(g => (IEnumerable<PoleRow>)g.OrderBy(r => r.Station).ToList());

        private static double Dist(Pt2 a, Pt2 b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
    }
}
