using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using YFaster.Core.Export;
using YFaster.Core.Geometry;

namespace YFaster.Core.GiaoThong
{
    [Description("Tham số YT_GT_CONG: bảng yếu tố đường cong nằm của một hoặc nhiều tuyến.")]
    public sealed class CurveTableInput
    {
        [Description("Tên các tuyến (Alignment) cần lập bảng. Rỗng = mọi tuyến trong bản vẽ.")]
        public List<string> AlignmentNames { get; set; } = new List<string>();
        [Description("Tệp .xlsx cần ghi bảng. Bỏ trống = không ghi.")] public string? ExcelPath { get; set; }
    }

    [Description("Yếu tố một đường cong nằm (một đỉnh).")]
    public sealed class CurveElement
    {
        [Description("Tên tuyến.")] public string AlignmentName { get; set; } = string.Empty;
        [Description("Tên đỉnh: Đ1, Đ2... theo thứ tự lý trình.")] public string Name { get; set; } = string.Empty;
        [Description("Số thứ tự đỉnh trên tuyến, từ 1.")] public int Index { get; set; }
        [Description("Hướng rẽ: Trái hoặc Phải (theo chiều tăng lý trình).")] public string Turn { get; set; } = string.Empty;
        [Description("Góc chuyển hướng α (độ, luôn dương).")] public double Deflection { get; set; }
        [Description("Góc chuyển hướng dạng độ-phút-giây.")] public string DeflectionText { get; set; } = string.Empty;
        [Description("Bán kính cung tròn R (m). Null khi chỉ có chuyển tiếp.")] public double? Radius { get; set; }
        [Description("Chiều dài chuyển tiếp đầu (m), 0 nếu không có.")] public double SpiralIn { get; set; }
        [Description("Chiều dài chuyển tiếp cuối (m), 0 nếu không có.")] public double SpiralOut { get; set; }
        [Description("Chiều dài tiếp tuyến phía đầu T1 = TĐ→Đỉnh (m). Null khi không xác định được đỉnh.")] public double? Tangent1 { get; set; }
        [Description("Chiều dài tiếp tuyến phía cuối T2 = Đỉnh→TC (m).")] public double? Tangent2 { get; set; }
        [Description("Phân cự P = khoảng cách từ đỉnh tới điểm giữa đường cong (m).")] public double? External { get; set; }
        [Description("Chiều dài đường cong K = TC − TĐ, kể cả chuyển tiếp (m).")] public double Length { get; set; }
        [Description("Lý trình tiếp đầu TĐ (m).")] public double StationTD { get; set; }
        [Description("Lý trình nối đầu NĐ (m), null khi không có chuyển tiếp đầu.")] public double? StationND { get; set; }
        [Description("Lý trình điểm giữa P (m).")] public double StationMid { get; set; }
        [Description("Lý trình nối cuối NC (m).")] public double? StationNC { get; set; }
        [Description("Lý trình tiếp cuối TC (m).")] public double StationTC { get; set; }
        [Description("Lý trình đỉnh = TĐ + T1 (m).")] public double? StationPI { get; set; }
        [Description("Tọa độ đỉnh X (Bắc).")] public double? PINorthing { get; set; }
        [Description("Tọa độ đỉnh Y (Đông).")] public double? PIEasting { get; set; }
        [Description("Ghi chú, cảnh báo.")] public string Note { get; set; } = string.Empty;
    }

    [Description("Kết quả YT_GT_CONG.")]
    public sealed class CurveTableResult
    {
        public List<CurveElement> Curves { get; set; } = new List<CurveElement>();
        [Description("Số tuyến đã đọc.")] public int AlignmentCount { get; set; }
        [Description("Tệp .xlsx đã ghi (rỗng nếu không ghi).")] public string ExcelPath { get; set; } = string.Empty;
        public List<string> Notes { get; set; } = new List<string>();
    }

    /// <summary>Tính yếu tố đường cong từ hình học tuyến. Thuần, kiểm thử được. HỢP ĐỒNG.</summary>
    public static class CurveElementCalculator
    {
        /// <summary>
        /// Với mỗi đỉnh: hướng vào lấy tại TĐ (nhìn về phía sau), hướng ra tại TC (nhìn về phía trước); đỉnh = giao hai tiếp tuyến;
        /// α = góc giữa hai hướng (dương = rẽ trái vì trục bản vẽ y = Bắc); T1 = |TĐ−Đỉnh|, T2 = |Đỉnh−TC|; P = |Đỉnh − điểm giữa|;
        /// K = TC − TĐ. Hai tiếp tuyến gần song song (α &lt; 1e-6 rad) hoặc α ≥ 179° thì không tính đỉnh, T, P.
        /// </summary>
        public static List<CurveElement> Compute(string alignmentName, AlignmentGeometry geom, IReadOnlyList<CurveGroup> groups)
        {
            if (geom == null) throw new ArgumentNullException(nameof(geom));
            if (groups == null) throw new ArgumentNullException(nameof(groups));
            var list = new List<CurveElement>();
            foreach (var g in groups)
            {
                var e = new CurveElement
                {
                    AlignmentName = alignmentName ?? string.Empty,
                    Index = g.Index,
                    Name = "Đ" + g.Index.ToString(CultureInfo.InvariantCulture),
                    Radius = g.Radius,
                    SpiralIn = g.SpiralInLength,
                    SpiralOut = g.SpiralOutLength,
                    Length = g.EndStation - g.StartStation,
                    StationTD = g.StartStation,
                    StationND = g.ArcStartStation,
                    StationMid = g.MidStation,
                    StationNC = g.ArcEndStation,
                    StationTC = g.EndStation,
                };
                var notes = new List<string>(g.Notes);

                Pt2 pTD = geom.PointAt(g.StartStation), pTC = geom.PointAt(g.EndStation);
                Pt2 dIn = geom.DirectionAt(g.StartStation, true), dOut = geom.DirectionAt(g.EndStation, false);
                double cross = (dIn.X * dOut.Y) - (dIn.Y * dOut.X);
                double alpha = TotalDeflection(geom, g.StartStation, g.EndStation, dIn, dOut);
                e.Deflection = Math.Abs(alpha) * 180.0 / Math.PI;
                e.DeflectionText = AngleFormatter.Dms(e.Deflection);
                e.Turn = alpha > 0 ? "Trái" : "Phải";

                if (Math.Abs(alpha) < 1e-6)
                {
                    notes.Add("Hai tiếp tuyến gần song song: không xác định đỉnh.");
                }
                else if (e.Deflection >= 179.0)
                {
                    notes.Add("Góc chuyển hướng ≥ 179°: không tính đỉnh (đường cong vòng).");
                }
                else if (Math.Abs(cross) < 1e-9)
                {
                    notes.Add("Hai tiếp tuyến song song: không xác định đỉnh.");
                }
                else
                {
                    // Giao 2 đường: pTD + t·dIn = pTC + u·dOut
                    double rx = pTC.X - pTD.X, ry = pTC.Y - pTD.Y;
                    double t = ((rx * dOut.Y) - (ry * dOut.X)) / cross;
                    var pi = new Pt2(pTD.X + (t * dIn.X), pTD.Y + (t * dIn.Y));
                    e.PIEasting = pi.X;
                    e.PINorthing = pi.Y;
                    e.Tangent1 = Dist(pTD, pi);
                    e.Tangent2 = Dist(pi, pTC);
                    e.External = Dist(pi, geom.PointAt(g.MidStation));
                    e.StationPI = g.StartStation + e.Tangent1;
                    if (Math.Abs(e.Tangent1.Value - e.Tangent2.Value) > 0.01)
                        notes.Add("Đường cong không đối xứng (T1 ≠ T2): P đo tới điểm giữa lý trình, chỉ là gần đúng.");
                }

                e.Note = string.Join(" ", notes);
                list.Add(e);
            }
            return list;
        }

        /// <summary>
        /// Góc chuyển hướng có dấu (rad), cộng dồn góc quay giữa các hướng lấy mẫu mỗi ≤ 2 m dọc đường cong,
        /// nên đúng cả đường cong quay quá 180° (cong vòng, đường đèo).
        /// </summary>
        private static double TotalDeflection(AlignmentGeometry geom, double s0, double s1, Pt2 dIn, Pt2 dOut)
        {
            int n = Math.Max(1, (int)Math.Ceiling((s1 - s0) / 2.0));
            double total = 0;
            Pt2 prev = dIn;
            for (int i = 1; i <= n; i++)
            {
                Pt2 d = i == n ? dOut : geom.DirectionAt(s0 + ((s1 - s0) * i / n), true);
                total += Math.Atan2((prev.X * d.Y) - (prev.Y * d.X), (prev.X * d.X) + (prev.Y * d.Y));
                prev = d;
            }
            return total;
        }

        private static double Dist(Pt2 a, Pt2 b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
    }

    /// <summary>Định dạng góc.</summary>
    public static class AngleFormatter
    {
        /// <summary>Độ thập phân → "25°30'15\"" (giây làm tròn số nguyên, có nhớ sang phút/độ).</summary>
        public static string Dms(double degrees)
        {
            if (double.IsNaN(degrees) || double.IsInfinity(degrees)) return string.Empty;
            string sign = degrees < 0 ? "-" : string.Empty;
            long totalSec = (long)Math.Round(Math.Abs(degrees) * 3600.0, MidpointRounding.AwayFromZero);
            long d = totalSec / 3600, m = (totalSec % 3600) / 60, s = totalSec % 60;
            return sign + d.ToString(CultureInfo.InvariantCulture) + "°" + m.ToString("00", CultureInfo.InvariantCulture) + "'"
                   + s.ToString("00", CultureInfo.InvariantCulture) + "\"";
        }
    }

    /// <summary>Bảng yếu tố cong: tiêu đề cột, dòng hiển thị, sheet Excel.</summary>
    public static class CurveTable
    {
        public static readonly string[] Headers =
        {
            "Tuyến", "Đỉnh", "Rẽ", "Góc α", "R (m)", "Lct đầu (m)", "Lct cuối (m)", "T (m)", "P (m)", "K (m)",
            "Lý trình TĐ", "Lý trình P", "Lý trình TC", "Lý trình đỉnh", "X đỉnh (Bắc)", "Y đỉnh (Đông)", "Ghi chú",
        };

        /// <summary>T hiển thị: "T1" hoặc "T1 / T2" khi lệch quá 0,01 m.</summary>
        public static string TangentText(CurveElement c, IFormatProvider fmt)
        {
            if (!c.Tangent1.HasValue) return string.Empty;
            string t1 = c.Tangent1.Value.ToString("0.00", fmt);
            return c.Tangent2.HasValue && Math.Abs(c.Tangent1.Value - c.Tangent2.Value) > 0.01
                ? t1 + " / " + c.Tangent2.Value.ToString("0.00", fmt)
                : t1;
        }

        public static List<IReadOnlyList<string>> Rows(IEnumerable<CurveElement> curves, IFormatProvider fmt)
        {
            string N(double? v, string f = "0.00") => v.HasValue ? v.Value.ToString(f, fmt) : string.Empty;
            string L(double v) => v > 0 ? v.ToString("0.00", fmt) : string.Empty;
            return curves.Select(c => (IReadOnlyList<string>)new[]
            {
                c.AlignmentName, c.Name, c.Turn, c.DeflectionText, N(c.Radius), L(c.SpiralIn), L(c.SpiralOut), TangentText(c, fmt),
                N(c.External), c.Length.ToString("0.00", fmt),
                StationFormatter.Format(c.StationTD), StationFormatter.Format(c.StationMid), StationFormatter.Format(c.StationTC),
                c.StationPI.HasValue ? StationFormatter.Format(c.StationPI.Value) : string.Empty,
                N(c.PINorthing, "0.000"), N(c.PIEasting, "0.000"), c.Note,
            }).ToList();
        }

        /// <summary>Mỗi tuyến một sheet "BẢNG YẾU TỐ CONG: &lt;tuyến&gt;" (cột Tuyến bỏ đi).</summary>
        public static XlsxWorkbook ToWorkbook(CurveTableResult res)
        {
            if (res == null) throw new ArgumentNullException(nameof(res));
            var wb = new XlsxWorkbook();
            var byAlignment = res.Curves.GroupBy(c => c.AlignmentName).ToList();
            if (byAlignment.Count == 0)
            {
                var empty = wb.AddSheet("Yeu to cong");
                empty.TitleLines.Add("BẢNG YẾU TỐ CONG");
                empty.TitleLines.Add("Không có đường cong nào.");
                return wb;
            }
            foreach (var grp in byAlignment)
            {
                var sh = wb.AddSheet(string.IsNullOrWhiteSpace(grp.Key) ? "Yeu to cong" : grp.Key);
                sh.TitleLines.Add("BẢNG YẾU TỐ CONG: " + grp.Key);
                sh.TitleLines.Add("α góc chuyển hướng; T tiếp tuyến; P phân cự; K chiều dài đường cong (kể cả chuyển tiếp). Tọa độ X hướng Bắc, Y hướng Đông.");
                sh.Headers.AddRange(new[]
                {
                    "Đỉnh", "Rẽ", "Góc α", "R (m)", "Lct đầu (m)", "Lct cuối (m)", "T1 (m)", "T2 (m)", "P (m)", "K (m)",
                    "Lý trình TĐ", "Lý trình NĐ", "Lý trình P", "Lý trình NC", "Lý trình TC", "Lý trình đỉnh", "X đỉnh (m)", "Y đỉnh (m)", "Ghi chú",
                });
                foreach (int c in new[] { 3, 4, 5, 6, 7, 8, 9 }) sh.ColumnFormats[c] = "0.00";
                sh.ColumnFormats[16] = "0.000";
                sh.ColumnFormats[17] = "0.000";
                for (int c = 10; c <= 15; c++) sh.ColumnWidths[c] = 13;
                sh.ColumnWidths[16] = 14;
                sh.ColumnWidths[17] = 14;
                sh.ColumnWidths[18] = 40;
                foreach (var e in grp)
                {
                    sh.AddRow(e.Name, e.Turn, e.DeflectionText, e.Radius, e.SpiralIn > 0 ? e.SpiralIn : (double?)null,
                        e.SpiralOut > 0 ? e.SpiralOut : (double?)null, e.Tangent1, e.Tangent2, e.External, e.Length,
                        StationFormatter.Format(e.StationTD), e.StationND.HasValue ? StationFormatter.Format(e.StationND.Value) : null,
                        StationFormatter.Format(e.StationMid), e.StationNC.HasValue ? StationFormatter.Format(e.StationNC.Value) : null,
                        StationFormatter.Format(e.StationTC), e.StationPI.HasValue ? StationFormatter.Format(e.StationPI.Value) : null,
                        e.PINorthing, e.PIEasting, e.Note);
                }
            }
            return wb;
        }
    }
}
