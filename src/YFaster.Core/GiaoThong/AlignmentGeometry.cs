using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using YFaster.Core.Geometry;

namespace YFaster.Core.GiaoThong
{
    /// <summary>Loại phân đoạn hình học của tuyến.</summary>
    public enum SegmentKind
    {
        /// <summary>Đoạn thẳng.</summary>
        Thang = 0,
        /// <summary>Cung tròn.</summary>
        Cung = 1,
        /// <summary>Đường cong chuyển tiếp (clothoid...).</summary>
        ChuyenTiep = 2,
    }

    /// <summary>Một phân đoạn của tuyến theo lý trình (đọc từ sub-entity của Alignment).</summary>
    [Description("Phân đoạn hình học của tuyến.")]
    public sealed class AlignmentSegment
    {
        public SegmentKind Kind { get; set; }
        [Description("Lý trình đầu phân đoạn (m).")] public double StartStation { get; set; }
        [Description("Lý trình cuối phân đoạn (m).")] public double EndStation { get; set; }
        [Description("Bán kính cung tròn (m). Chỉ có khi Kind = Cung.")] public double? Radius { get; set; }
    }

    /// <summary>Một đường cong (đỉnh) gồm cung tròn và các đường cong chuyển tiếp hai bên.</summary>
    public sealed class CurveGroup
    {
        /// <summary>Số thứ tự đỉnh, từ 1.</summary>
        public int Index { get; set; }
        /// <summary>Lý trình tiếp đầu (TĐ): đầu đường cong, kể cả chuyển tiếp.</summary>
        public double StartStation { get; set; }
        /// <summary>Lý trình tiếp cuối (TC).</summary>
        public double EndStation { get; set; }
        /// <summary>Lý trình nối đầu (NĐ) = đầu cung tròn. Null khi không có chuyển tiếp đầu.</summary>
        public double? ArcStartStation { get; set; }
        /// <summary>Lý trình nối cuối (NC) = cuối cung tròn. Null khi không có chuyển tiếp cuối.</summary>
        public double? ArcEndStation { get; set; }
        /// <summary>Bán kính cung tròn. Null khi đường cong chỉ gồm chuyển tiếp.</summary>
        public double? Radius { get; set; }
        public double SpiralInLength => ArcStartStation.HasValue ? ArcStartStation.Value - StartStation : 0;
        public double SpiralOutLength => ArcEndStation.HasValue ? EndStation - ArcEndStation.Value : 0;
        /// <summary>Lý trình giữa đường cong (cọc P).</summary>
        public double MidStation => (StartStation + EndStation) / 2.0;
        public List<string> Notes { get; } = new List<string>();
    }

    /// <summary>Hàm tọa độ bản vẽ (x = Đông, y = Bắc) của điểm trên tim tuyến tại lý trình.</summary>
    public delegate Pt2 StationPointLocator(double station);

    /// <summary>Hình học tuyến dạng thuần: danh sách phân đoạn + hàm tọa độ theo lý trình. Không phụ thuộc Civil 3D.</summary>
    public sealed class AlignmentGeometry
    {
        /// <summary>Bước sai phân (m) để lấy hướng tuyến tại một lý trình.</summary>
        public const double DirectionStep = 0.01;

        public AlignmentGeometry(double startStation, double endStation, IEnumerable<AlignmentSegment> segments, StationPointLocator pointAt)
        {
            if (double.IsNaN(startStation) || double.IsNaN(endStation) || endStation <= startStation)
                throw new ArgumentException("Lý trình đầu/cuối tuyến không hợp lệ.");
            StartStation = startStation;
            EndStation = endStation;
            Segments = (segments ?? throw new ArgumentNullException(nameof(segments)))
                .Where(s => s != null && s.EndStation > s.StartStation)
                .OrderBy(s => s.StartStation)
                .ToList();
            PointAt = pointAt ?? throw new ArgumentNullException(nameof(pointAt));
        }

        public double StartStation { get; }
        public double EndStation { get; }
        public IReadOnlyList<AlignmentSegment> Segments { get; }
        public StationPointLocator PointAt { get; }

        /// <summary>
        /// Véc tơ đơn vị hướng tuyến tại lý trình. Sai phân bậc 2 một phía: <paramref name="lookBack"/> = true lấy các điểm
        /// phía sau (chính xác tuyệt đối khi phía sau là đoạn thẳng, dùng tại TĐ), false lấy phía trước (dùng tại TC).
        /// Hết tuyến về một phía thì tự đổi phía.
        /// </summary>
        public Pt2 DirectionAt(double station, bool lookBack)
        {
            double h = DirectionStep;
            bool back = lookBack ? station - (2 * h) >= StartStation - 1e-9 : station + (2 * h) > EndStation + 1e-9;
            Pt2 p0 = PointAt(station);
            double dx, dy;
            if (back)
            {
                Pt2 p1 = PointAt(station - h), p2 = PointAt(station - (2 * h));
                dx = (3 * p0.X) - (4 * p1.X) + p2.X;
                dy = (3 * p0.Y) - (4 * p1.Y) + p2.Y;
            }
            else
            {
                Pt2 p1 = PointAt(station + h), p2 = PointAt(station + (2 * h));
                dx = (-3 * p0.X) + (4 * p1.X) - p2.X;
                dy = (-3 * p0.Y) + (4 * p1.Y) - p2.Y;
            }
            double len = Math.Sqrt((dx * dx) + (dy * dy));
            if (len < 1e-12) throw new InvalidOperationException("Không xác định được hướng tuyến tại lý trình " + station.ToString(CultureInfo.InvariantCulture));
            return new Pt2(dx / len, dy / len);
        }
    }

    /// <summary>Gom các phân đoạn cong liền nhau thành từng đỉnh (chuyển tiếp – cung – chuyển tiếp). HỢP ĐỒNG.</summary>
    public static class CurveGrouper
    {
        /// <summary>Hai phân đoạn được coi là nối tiếp khi lý trình lệch không quá giá trị này (m).</summary>
        public const double JoinTolerance = 0.001;

        /// <summary>
        /// Quy tắc: chuỗi phân đoạn không thẳng liền nhau được tách theo cung tròn; mỗi cung là một đỉnh. Chuyển tiếp đứng trước
        /// cung đầu tiên gắn vào cung đó, đứng sau cung cuối gắn vào cung cuối. Giữa hai cung có m chuyển tiếp thì (m+1)/2 cái đầu
        /// gắn vào cung trước, còn lại gắn vào cung sau. Hai cung liền nhau (cong ghép, cong ngược chiều) là hai đỉnh.
        /// Chuỗi chỉ có chuyển tiếp (không cung) là một đỉnh không có bán kính, kèm ghi chú.
        /// </summary>
        public static List<CurveGroup> Group(IReadOnlyList<AlignmentSegment> segments)
        {
            if (segments == null) throw new ArgumentNullException(nameof(segments));
            var sorted = segments.Where(s => s != null).OrderBy(s => s.StartStation).ToList();
            var runs = new List<List<AlignmentSegment>>();
            List<AlignmentSegment>? run = null;
            foreach (var s in sorted)
            {
                if (s.Kind == SegmentKind.Thang)
                {
                    run = null;
                    continue;
                }
                if (run == null || Math.Abs(s.StartStation - run[run.Count - 1].EndStation) > JoinTolerance)
                {
                    run = new List<AlignmentSegment>();
                    runs.Add(run);
                }
                run.Add(s);
            }

            var groups = new List<CurveGroup>();
            foreach (var r in runs)
            {
                var arcIdx = Enumerable.Range(0, r.Count).Where(i => r[i].Kind == SegmentKind.Cung).ToList();
                if (arcIdx.Count == 0)
                {
                    var g = new CurveGroup { StartStation = r[0].StartStation, EndStation = r[r.Count - 1].EndStation };
                    g.Notes.Add("Đường cong chỉ gồm chuyển tiếp, không có cung tròn.");
                    groups.Add(g);
                    continue;
                }

                for (int k = 0; k < arcIdx.Count; k++)
                {
                    int a = arcIdx[k];
                    int first = k == 0 ? 0 : arcIdx[k - 1] + 1 + Half(arcIdx[k - 1], a);
                    int last = k == arcIdx.Count - 1 ? r.Count - 1 : a + Half(a, arcIdx[k + 1]);
                    var arc = r[a];
                    var g = new CurveGroup
                    {
                        StartStation = r[first].StartStation,
                        EndStation = r[last].EndStation,
                        Radius = arc.Radius,
                        ArcStartStation = first < a ? arc.StartStation : (double?)null,
                        ArcEndStation = last > a ? arc.EndStation : (double?)null,
                    };
                    if (first < a - 1 || last > a + 1) g.Notes.Add("Nhiều đoạn chuyển tiếp liền nhau.");
                    if (k > 0 && arcIdx[k - 1] + 1 == a) g.Notes.Add("Nối trực tiếp với cung trước (cong ghép/ngược chiều, không có đoạn chêm).");
                    if (k < arcIdx.Count - 1 && (arcIdx[k + 1] - a - 1) % 2 == 1) g.Notes.Add("Chuyển tiếp lẻ giữa đỉnh này và đỉnh sau: đã gắn vào đỉnh này.");
                    groups.Add(g);
                }
            }

            for (int i = 0; i < groups.Count; i++) groups[i].Index = i + 1;
            return groups;
        }

        // Số chuyển tiếp giữa cung a và cung b gắn vào cung a: (m + 1) / 2
        private static int Half(int a, int b) => (b - a - 1 + 1) / 2;
    }
}
