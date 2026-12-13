using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YFaster.Core.Export;
using YFaster.Core.Geometry;

namespace YFaster.Core.SanNen
{
    /// <summary>Hàm lấy cao độ tại (x, y) bản vẽ; trả null khi ngoài phạm vi mặt.</summary>
    public delegate double? ElevationSampler(double x, double y);

    /// <summary>Định nghĩa lưới ô vuông phủ ranh giới.</summary>
    public sealed class GridDefinition
    {
        public GridDefinition(double originX, double originY, double cellSize, int columns, int rows)
        {
            if (!(cellSize > 0)) throw new ArgumentOutOfRangeException(nameof(cellSize), "Cạnh ô phải > 0.");
            OriginX = originX; OriginY = originY; CellSize = cellSize; Columns = columns; Rows = rows;
        }

        public double OriginX { get; }
        public double OriginY { get; }
        public double CellSize { get; }
        public int Columns { get; }
        public int Rows { get; }

        public double NodeX(int i) => OriginX + (i * CellSize);
        public double NodeY(int j) => OriginY + (j * CellSize);

        /// <summary>Lưới phủ hình bao của ranh giới. snap = gốc bắt về bội số cạnh ô.</summary>
        public static GridDefinition Cover(IReadOnlyList<Pt2> boundary, double cellSize, bool snap, int maxCells = 250000)
        {
            if (boundary == null || boundary.Count < 3) throw new ArgumentException("Ranh giới cần ít nhất 3 đỉnh.", nameof(boundary));
            if (!(cellSize > 0)) throw new ArgumentOutOfRangeException(nameof(cellSize), "Cạnh ô phải > 0.");
            double minX = boundary.Min(p => p.X), minY = boundary.Min(p => p.Y);
            double maxX = boundary.Max(p => p.X), maxY = boundary.Max(p => p.Y);
            double ox = snap ? Math.Floor(minX / cellSize) * cellSize : minX;
            double oy = snap ? Math.Floor(minY / cellSize) * cellSize : minY;
            int cols = Math.Max(1, (int)Math.Ceiling(((maxX - ox) / cellSize) - 1e-9));
            int rows = Math.Max(1, (int)Math.Ceiling(((maxY - oy) / cellSize) - 1e-9));
            if ((long)cols * rows > maxCells)
                throw new ArgumentException("Lưới quá dày: " + cols + " × " + rows + " ô (tối đa " + maxCells + "). Tăng cạnh ô.");
            return new GridDefinition(ox, oy, cellSize, cols, rows);
        }

        /// <summary>Tên ô kiểu Excel: cột chữ (A, B, ... AA) + hàng số từ 1, A1 ở góc dưới trái.</summary>
        public static string CellName(int i, int j) => XlsxWorkbook.ColumnName(i) + (j + 1).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Khối lượng đào đắp san nền theo lưới ô vuông. Logic thuần (không cần Civil 3D):
    /// cao độ tự nhiên/thiết kế lấy qua <see cref="ElevationSampler"/>.
    /// Quy ước dấu: h = Z thiết kế − Z tự nhiên; h &gt; 0 đắp, h &lt; 0 đào.
    /// </summary>
    public static class GridVolumeCalculator
    {
        private const double FullTol = 1e-6;

        public static GridVolumeResult Compute(IReadOnlyList<Pt2> boundary, double cellSize, bool snapOrigin,
                                               GridVolumeMethod method, ElevationSampler existing, ElevationSampler design)
        {
            if (existing == null) throw new ArgumentNullException(nameof(existing));
            if (design == null) throw new ArgumentNullException(nameof(design));
            var poly = Polygon2D.Normalize(boundary ?? throw new ArgumentNullException(nameof(boundary)));
            if (poly.Count < 3 || Polygon2D.Area(poly) <= 0) throw new ArgumentException("Ranh giới không hợp lệ (ít hơn 3 đỉnh hoặc diện tích 0).");

            var grid = GridDefinition.Cover(poly, cellSize, snapOrigin);
            var res = new GridVolumeResult
            {
                CellSize = grid.CellSize,
                OriginX = grid.OriginX,
                OriginY = grid.OriginY,
                Columns = grid.Columns,
                Rows = grid.Rows,
                Method = method,
                BoundaryArea = Polygon2D.Area(poly),
            };

            var nodes = new Dictionary<long, GridNode>();
            GridNode Node(int i, int j)
            {
                long key = ((long)i << 32) | (uint)j;
                if (nodes.TryGetValue(key, out var n)) return n;
                double x = grid.NodeX(i), y = grid.NodeY(j);
                double? ze = existing(x, y), zd = design(x, y);
                n = new GridNode { I = i, J = j, X = x, Y = y, ExistingZ = ze, DesignZ = zd, Height = ze.HasValue && zd.HasValue ? zd - ze : null };
                nodes[key] = n;
                return n;
            }

            double a = grid.CellSize, fullArea = a * a;
            int missing = 0;
            for (int j = 0; j < grid.Rows; j++)
            {
                for (int i = 0; i < grid.Columns; i++)
                {
                    double x0 = grid.NodeX(i), y0 = grid.NodeY(j), x1 = x0 + a, y1 = y0 + a;
                    var square = new[] { new Pt2(x0, y0), new Pt2(x1, y0), new Pt2(x1, y1), new Pt2(x0, y1) };
                    var clipped = Polygon2D.ClipByConvex(poly, square);
                    double area = Polygon2D.Area(clipped);
                    if (area <= fullArea * FullTol) continue;

                    var corners = new[] { Node(i, j), Node(i + 1, j), Node(i + 1, j + 1), Node(i, j + 1) };
                    var cell = new GridCell
                    {
                        Name = GridDefinition.CellName(i, j),
                        I = i,
                        J = j,
                        Area = area,
                        Status = area >= fullArea * (1 - FullTol) ? CellStatus.Day : CellStatus.Le,
                        CornerHeights = corners.Select(c => c.Height).ToList(),
                    };
                    cell.DesignSlopePercent = SlopePercent(corners.Select(c => c.DesignZ).ToArray(), a, out _);

                    if (corners.Any(c => !c.Height.HasValue))
                    {
                        cell.Status = CellStatus.ThieuCaoDo;
                        missing++;
                    }
                    else
                    {
                        double[] h = corners.Select(c => c.Height!.Value).ToArray();
                        cell.MeanHeight = h.Average();
                        double cut, fill;
                        if (method == GridVolumeMethod.OVuong)
                        {
                            SquareVolume(h, a, out cut, out fill);
                            double ratio = area / fullArea;
                            cut *= ratio;
                            fill *= ratio;
                        }
                        else
                        {
                            TriangleMethod(poly, cell.Status == CellStatus.Day ? null : poly, x0, y0, a, h, out cut, out fill);
                        }
                        cell.Cut = cut;
                        cell.Fill = fill;
                        res.ComputedArea += area;
                    }
                    res.Cells.Add(cell);
                }
            }

            res.Nodes = nodes.Values.OrderBy(n => n.J).ThenBy(n => n.I).ToList();
            res.TotalCut = res.Cells.Sum(c => c.Cut);
            res.TotalFill = res.Cells.Sum(c => c.Fill);
            res.Balance = res.TotalFill - res.TotalCut;
            if (missing > 0)
                res.Notes.Add(missing + " ô thiếu cao độ ở góc (nằm ngoài phạm vi mặt tự nhiên/thiết kế), không tính khối lượng. "
                              + "Mở rộng mặt hoặc thu hẹp ranh giới.");
            if (method == GridVolumeMethod.OVuong && res.Cells.Any(c => c.Status == CellStatus.Le))
                res.Notes.Add("Ô lẻ (bị ranh giới cắt) tính theo tỉ lệ diện tích, dùng chiều cao 4 góc của ô đầy đủ.");
            return res;
        }

        /// <summary>
        /// Phương pháp ô vuông. h = chiều cao 4 góc. Ô cùng dấu: V = a²·Σh/4.
        /// Ô chuyển tiếp: V_đắp = a²·(Σh⁺)²/(4·Σ|h|), V_đào = a²·(Σ|h⁻|)²/(4·Σ|h|).
        /// </summary>
        public static void SquareVolume(IReadOnlyList<double> h, double a, out double cut, out double fill)
        {
            double pos = 0, neg = 0;
            foreach (double v in h)
            {
                if (v > 0) pos += v; else neg += -v;
            }
            double a2 = a * a;
            if (neg == 0) { fill = a2 * pos / 4; cut = 0; return; }
            if (pos == 0) { cut = a2 * neg / 4; fill = 0; return; }
            double sum = pos + neg;
            fill = a2 * pos * pos / (4 * sum);
            cut = a2 * neg * neg / (4 * sum);
        }

        /// <summary>
        /// Chia ô thành 2 tam giác theo đường chéo dưới trái – trên phải, mỗi tam giác h tuyến tính.
        /// clip != null: cắt tam giác bằng ranh giới rồi tính trên phần giao (chính xác với ô lẻ).
        /// </summary>
        private static void TriangleMethod(IReadOnlyList<Pt2> poly, IReadOnlyList<Pt2>? clip, double x0, double y0, double a,
                                           double[] h, out double cut, out double fill)
        {
            cut = fill = 0;
            var p = new[] { new Pt2(x0, y0), new Pt2(x0 + a, y0), new Pt2(x0 + a, y0 + a), new Pt2(x0, y0 + a) };
            var tris = new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 3 } };
            foreach (var t in tris)
            {
                Pt2 A = p[t[0]], B = p[t[1]], C = p[t[2]];
                double hA = h[t[0]], hB = h[t[1]], hC = h[t[2]];
                if (clip == null)
                {
                    TriangleVolume(Polygon2D.Area(new[] { A, B, C }), hA, hB, hC, out double c, out double f);
                    cut += c; fill += f;
                    continue;
                }
                var part = Polygon2D.ClipByConvex(clip, new[] { A, B, C });
                if (part.Count < 3) continue;
                // Mặt phẳng h(x,y) của tam giác gốc
                Func<Pt2, double> hf = Plane(A, B, C, hA, hB, hC);
                for (int k = 1; k + 1 < part.Count; k++)
                {
                    Pt2 P = part[0], Q = part[k], R = part[k + 1];
                    double ar = Polygon2D.Area(new[] { P, Q, R });
                    if (ar <= 0) continue;
                    TriangleVolume(ar, hf(P), hf(Q), hf(R), out double c, out double f);
                    cut += c; fill += f;
                }
            }
        }

        private static Func<Pt2, double> Plane(Pt2 A, Pt2 B, Pt2 C, double hA, double hB, double hC)
        {
            double det = ((B.X - A.X) * (C.Y - A.Y)) - ((C.X - A.X) * (B.Y - A.Y));
            double gx = (((hB - hA) * (C.Y - A.Y)) - ((hC - hA) * (B.Y - A.Y))) / det;
            double gy = (((B.X - A.X) * (hC - hA)) - ((C.X - A.X) * (hB - hA))) / det;
            return q => hA + (gx * (q.X - A.X)) + (gy * (q.Y - A.Y));
        }

        /// <summary>
        /// Khối lượng chính xác của lăng trụ tam giác diện tích S với chiều cao tuyến tính h1, h2, h3,
        /// tách phần dương (đắp) và âm (đào). Một đỉnh khác dấu: V_đỉnh = S·|h|³/(3·(|h|+|h_b|)·(|h|+|h_c|)).
        /// </summary>
        public static void TriangleVolume(double area, double h1, double h2, double h3, out double cut, out double fill)
        {
            double net = area * (h1 + h2 + h3) / 3;
            int pos = (h1 > 0 ? 1 : 0) + (h2 > 0 ? 1 : 0) + (h3 > 0 ? 1 : 0);
            int neg = (h1 < 0 ? 1 : 0) + (h2 < 0 ? 1 : 0) + (h3 < 0 ? 1 : 0);
            if (neg == 0) { fill = Math.Max(0, net); cut = 0; return; }
            if (pos == 0) { cut = Math.Max(0, -net); fill = 0; return; }

            // Đỉnh "lẻ" là đỉnh duy nhất mang dấu thiểu số
            double[] hs = { h1, h2, h3 };
            bool lonePositive = pos == 1;
            int lone = Array.FindIndex(hs, v => lonePositive ? v > 0 : v < 0);
            double hl = Math.Abs(hs[lone]);
            double hb = Math.Abs(hs[(lone + 1) % 3]), hc = Math.Abs(hs[(lone + 2) % 3]);
            double vLone = area * hl * hl * hl / (3 * (hl + hb) * (hl + hc));
            if (lonePositive)
            {
                fill = vLone;
                cut = fill - net; // net = fill − cut
            }
            else
            {
                cut = vLone;
                fill = net + cut;
            }
            if (cut < 0) cut = 0;
            if (fill < 0) fill = 0;
        }

        /// <summary>
        /// Độ dốc (%) của mặt qua 4 góc ô (dưới trái, dưới phải, trên phải, trên trái) theo gradient trung bình.
        /// azimuth: hướng dốc xuống, độ từ Bắc theo chiều kim đồng hồ. Null nếu thiếu cao độ.
        /// </summary>
        public static double? SlopePercent(IReadOnlyList<double?> z, double a, out double azimuth)
        {
            azimuth = 0;
            if (z.Count != 4 || z.Any(v => !v.HasValue)) return null;
            double z1 = z[0]!.Value, z2 = z[1]!.Value, z3 = z[2]!.Value, z4 = z[3]!.Value;
            double gx = ((z2 + z3) - (z1 + z4)) / (2 * a);
            double gy = ((z3 + z4) - (z1 + z2)) / (2 * a);
            double g = Math.Sqrt((gx * gx) + (gy * gy));
            if (g > 0)
            {
                // hướng xuống = −gradient; phương vị đo từ +y (Bắc) theo chiều kim đồng hồ
                double deg = Math.Atan2(-gx, -gy) * 180 / Math.PI;
                azimuth = deg < 0 ? deg + 360 : deg;
            }
            return g * 100;
        }

        // ---------- Xuất Excel ----------

        /// <summary>
        /// Bảng khối lượng mặc định (chờ chỉnh theo mẫu của Yan): sheet "Khoi luong" theo ô và sheet "Cao do nut".
        /// </summary>
        public static XlsxWorkbook ToWorkbook(GridVolumeResult r, string title)
        {
            var wb = new XlsxWorkbook();
            var sh = wb.AddSheet("Khoi luong");
            sh.TitleLines.Add(string.IsNullOrWhiteSpace(title) ? "BẢNG TÍNH KHỐI LƯỢNG SAN NỀN" : title);
            sh.TitleLines.Add("Phương pháp: " + (r.Method == GridVolumeMethod.OVuong ? "lưới ô vuông" : "lưới ô vuông chia tam giác")
                              + ", cạnh ô " + r.CellSize.ToString("0.##", CultureInfo.InvariantCulture) + " m. h = cao độ thiết kế − cao độ tự nhiên (h > 0 đắp, h < 0 đào).");
            sh.Headers.AddRange(new[] { "STT", "Ô", "Diện tích\n(m²)", "h1\n(m)", "h2\n(m)", "h3\n(m)", "h4\n(m)", "h tb\n(m)", "Đào\n(m³)", "Đắp\n(m³)", "Ghi chú" });
            for (int c = 2; c <= 2; c++) sh.ColumnFormats[c] = "#,##0.00";
            for (int c = 3; c <= 7; c++) sh.ColumnFormats[c] = "0.00";
            sh.ColumnFormats[8] = "#,##0.00";
            sh.ColumnFormats[9] = "#,##0.00";
            int no = 0;
            foreach (var c in r.Cells.OrderBy(c => c.J).ThenBy(c => c.I))
            {
                var hh = c.CornerHeights;
                object? H(int k) => k < hh.Count && hh[k].HasValue ? (object)hh[k]!.Value : null;
                string note = c.Status == CellStatus.Le ? "Ô lẻ" : c.Status == CellStatus.ThieuCaoDo ? "Thiếu cao độ" : string.Empty;
                sh.AddRow(++no, c.Name, c.Area, H(0), H(1), H(2), H(3), c.MeanHeight.HasValue ? (object)c.MeanHeight.Value : null,
                          c.Cut, c.Fill, note);
            }
            sh.AddRow(null, "Tổng cộng", r.ComputedArea, null, null, null, null, null, r.TotalCut, r.TotalFill, null).Bold = true;
            sh.AddRow(null, "Chênh lệch đắp − đào", null, null, null, null, null, null, null, r.Balance,
                      r.Balance >= 0 ? "Thiếu đất" : "Thừa đất").Bold = true;

            var sn = wb.AddSheet("Cao do nut");
            sn.Headers.AddRange(new[] { "Nút", "x (m)", "y (m)", "Z tự nhiên (m)", "Z thiết kế (m)", "h (m)" });
            sn.ColumnFormats[1] = "0.000";
            sn.ColumnFormats[2] = "0.000";
            sn.ColumnFormats[3] = "0.00";
            sn.ColumnFormats[4] = "0.00";
            sn.ColumnFormats[5] = "0.00";
            foreach (var n in r.Nodes)
            {
                sn.AddRow(XlsxWorkbook.ColumnName(n.I) + (n.J + 1).ToString(CultureInfo.InvariantCulture) + "'", n.X, n.Y,
                          n.ExistingZ.HasValue ? (object)n.ExistingZ.Value : null,
                          n.DesignZ.HasValue ? (object)n.DesignZ.Value : null,
                          n.Height.HasValue ? (object)n.Height.Value : null);
            }
            return wb;
        }
    }

    /// <summary>Kiểm tra độ dốc mặt thiết kế theo ô lưới.</summary>
    public static class SlopeChecker
    {
        public static SlopeCheckResult Check(IReadOnlyList<Pt2> boundary, double cellSize, bool snapOrigin,
                                             ElevationSampler design, double? minPercent, double? maxPercent)
        {
            if (design == null) throw new ArgumentNullException(nameof(design));
            var poly = Polygon2D.Normalize(boundary ?? throw new ArgumentNullException(nameof(boundary)));
            var grid = GridDefinition.Cover(poly, cellSize, snapOrigin);
            var res = new SlopeCheckResult { MinSlopeUsed = minPercent, MaxSlopeUsed = maxPercent };
            var slopes = new List<double>();
            double a = grid.CellSize;
            var zCache = new Dictionary<long, double?>();
            double? Z(int i, int j)
            {
                long key = ((long)i << 32) | (uint)j;
                if (!zCache.TryGetValue(key, out var z)) zCache[key] = z = design(grid.NodeX(i), grid.NodeY(j));
                return z;
            }

            int missing = 0;
            for (int j = 0; j < grid.Rows; j++)
                for (int i = 0; i < grid.Columns; i++)
                {
                    double x0 = grid.NodeX(i), y0 = grid.NodeY(j);
                    var sq = new[] { new Pt2(x0, y0), new Pt2(x0 + a, y0), new Pt2(x0 + a, y0 + a), new Pt2(x0, y0 + a) };
                    if (Polygon2D.Area(Polygon2D.ClipByConvex(poly, sq)) <= a * a * 1e-6) continue;
                    double? s = GridVolumeCalculator.SlopePercent(new[] { Z(i, j), Z(i + 1, j), Z(i + 1, j + 1), Z(i, j + 1) }, a, out double az);
                    if (!s.HasValue) { missing++; continue; }
                    slopes.Add(s.Value);
                    SlopeIssueKind? kind = null;
                    double limit = 0;
                    if (minPercent.HasValue && s.Value < minPercent.Value) { kind = SlopeIssueKind.NhoHonToiThieu; limit = minPercent.Value; }
                    else if (maxPercent.HasValue && s.Value > maxPercent.Value) { kind = SlopeIssueKind.LonHonToiDa; limit = maxPercent.Value; }
                    if (kind.HasValue)
                    {
                        res.Issues.Add(new SlopeIssue
                        {
                            CellName = GridDefinition.CellName(i, j),
                            CenterX = x0 + (a / 2),
                            CenterY = y0 + (a / 2),
                            SlopePercent = s.Value,
                            DownhillAzimuth = az,
                            Kind = kind.Value,
                            Limit = limit,
                        });
                    }
                }

            res.CellCount = slopes.Count;
            if (slopes.Count > 0)
            {
                res.MinSlopeFound = slopes.Min();
                res.MaxSlopeFound = slopes.Max();
                res.MeanSlope = slopes.Average();
            }
            if (missing > 0) res.Notes.Add(missing + " ô thiếu cao độ thiết kế ở góc, không kiểm tra.");
            if (!minPercent.HasValue && !maxPercent.HasValue)
                res.Notes.Add("Chưa có ngưỡng độ dốc (tối thiểu/tối đa): chỉ thống kê, không đánh giá đạt/không đạt.");
            return res;
        }
    }
}
