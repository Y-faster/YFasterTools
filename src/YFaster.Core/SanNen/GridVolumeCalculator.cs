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
            double ox = snap ? Math.Floor((minX / cellSize) + 1e-9) * cellSize : minX; // dung sai số học khi ranh nằm đúng trên đường lưới
            double oy = snap ? Math.Floor((minY / cellSize) + 1e-9) * cellSize : minY;
            int cols = Math.Max(1, (int)Math.Ceiling(((maxX - ox) / cellSize) - 1e-9));
            int rows = Math.Max(1, (int)Math.Ceiling(((maxY - oy) / cellSize) - 1e-9));
            if ((long)cols * rows > maxCells)
                throw new ArgumentException("Lưới quá dày: " + cols + " × " + rows + " ô (tối đa " + maxCells + "). Tăng cạnh ô.");
            return new GridDefinition(ox, oy, cellSize, cols, rows);
        }

        /// <summary>
        /// Tên ô theo mẫu bảng thống kê: "H&lt;hàng&gt;:C&lt;cột&gt;", hàng đếm từ trên xuống (H1 = hàng phía Bắc),
        /// cột đếm từ trái sang (C1 = cột phía Tây).
        /// </summary>
        public string Name(int i, int j)
            => "H" + (Rows - j).ToString(CultureInfo.InvariantCulture) + ":C" + (i + 1).ToString(CultureInfo.InvariantCulture);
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
                                               GridVolumeMethod method, ElevationSampler existing, ElevationSampler design,
                                               double? mergeBelowPercent = null, string? areaName = null,
                                               IReadOnlyList<string>? manualMerges = null, GridDefinition? fixedGrid = null)
        {
            if (existing == null) throw new ArgumentNullException(nameof(existing));
            if (design == null) throw new ArgumentNullException(nameof(design));
            var poly = Polygon2D.Normalize(boundary ?? throw new ArgumentNullException(nameof(boundary)));
            if (poly.Count < 3 || Polygon2D.Area(poly) <= 0) throw new ArgumentException("Ranh giới không hợp lệ (ít hơn 3 đỉnh hoặc diện tích 0).");
            if (mergeBelowPercent.HasValue && (mergeBelowPercent.Value < 0 || mergeBelowPercent.Value >= 100))
                throw new ArgumentException("Tỉ lệ ghép ô lẻ phải trong [0, 100) %.");

            // fixedGrid: lưới chung nhiều lô (tên ô và số cột thống nhất toàn khu); null = lưới phủ riêng ranh này
            var grid = fixedGrid ?? GridDefinition.Cover(poly, cellSize, snapOrigin);
            var res = new GridVolumeResult
            {
                CellSize = grid.CellSize,
                OriginX = grid.OriginX,
                OriginY = grid.OriginY,
                Columns = grid.Columns,
                Rows = grid.Rows,
                Method = method,
                BoundaryArea = Polygon2D.Area(poly),
                AreaName = string.IsNullOrWhiteSpace(areaName) ? "SAN_NEN" : areaName!.Trim(),
            };

            // Nút lưới nằm đúng trên biên mặt TIN hay bị Civil 3D báo "ngoài mặt": thử lại quanh nút (bán kính ≤ 5 mm).
            // Đỉnh ô lẻ trên ranh dùng cách dò riêng (chỉ dò phía trong ranh), xem Vertex().
            ElevationSampler existingRaw = existing, designRaw = design;
            existing = Tolerant(existing);
            design = Tolerant(design);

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

            // Cao độ tại đỉnh bất kỳ (đỉnh ô lẻ nằm trên ranh), bộ nhớ đệm theo tọa độ làm tròn
            var vcache = new Dictionary<(long, long), CellVertex>();
            CellVertex Vertex(Pt2 p)
            {
                var key = ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6));
                if (vcache.TryGetValue(key, out var v)) return v;
                v = new CellVertex { X = p.X, Y = p.Y, ExistingZ = existingRaw(p.X, p.Y), DesignZ = designRaw(p.X, p.Y) };
                if (!v.ExistingZ.HasValue || !v.DesignZ.HasValue)
                {
                    // Đỉnh trên ranh (góc nhọn của lô): dò trong phần trong ranh, bước 5°, bán kính tới 2 cm
                    foreach (double r in new[] { 0.001, 0.005, 0.02 })
                    {
                        for (int k = 0; k < 72 && (!v.ExistingZ.HasValue || !v.DesignZ.HasValue); k++)
                        {
                            double t = k * Math.PI / 36, qx = p.X + (r * Math.Cos(t)), qy = p.Y + (r * Math.Sin(t));
                            if (!Polygon2D.Contains(poly, qx, qy)) continue;
                            v.ExistingZ ??= existingRaw(qx, qy);
                            v.DesignZ ??= designRaw(qx, qy);
                        }
                        if (v.ExistingZ.HasValue && v.DesignZ.HasValue) break;
                    }
                }
                vcache[key] = v;
                return v;
            }

            double a = grid.CellSize, fullArea = a * a;

            // 1) Cắt ô theo ranh
            var pieces = new Dictionary<(int, int), Piece>();
            int gi0 = Math.Max(0, (int)Math.Floor((poly.Min(p => p.X) - grid.OriginX) / a));
            int gi1 = Math.Min(grid.Columns - 1, (int)Math.Ceiling((poly.Max(p => p.X) - grid.OriginX) / a));
            int gj0 = Math.Max(0, (int)Math.Floor((poly.Min(p => p.Y) - grid.OriginY) / a));
            int gj1 = Math.Min(grid.Rows - 1, (int)Math.Ceiling((poly.Max(p => p.Y) - grid.OriginY) / a));
            for (int j = gj0; j <= gj1; j++)
            {
                for (int i = gi0; i <= gi1; i++)
                {
                    var clipped = Polygon2D.ClipByConvex(poly, Square(grid, i, j));
                    double area = Polygon2D.Area(clipped);
                    if (area <= fullArea * FullTol) continue;
                    pieces[(i, j)] = new Piece(i, j, clipped, area, area >= fullArea * (1 - FullTol));
                }
            }

            // 2a) Ghép thủ công "ô_lẻ>ô_nhận" (ví dụ "H3:C12>H3:C11"): hai ô phải kề cạnh
            if (manualMerges != null)
            {
                var byName = pieces.Values.ToDictionary(p => grid.Name(p.I, p.J), StringComparer.OrdinalIgnoreCase);
                foreach (string raw in manualMerges)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string[] parts = raw.Split('>');
                    if (parts.Length != 2 || !byName.TryGetValue(parts[0].Trim(), out var from) || !byName.TryGetValue(parts[1].Trim(), out var to))
                    {
                        res.Notes.Add("Bỏ qua ghép \"" + raw + "\": cần dạng H<hàng>:C<cột>>H<hàng>:C<cột>, cả hai ô nằm trong ranh.");
                        continue;
                    }
                    if (Math.Abs(from.I - to.I) + Math.Abs(from.J - to.J) != 1)
                    {
                        res.Notes.Add("Bỏ qua ghép \"" + raw + "\": hai ô không kề cạnh.");
                        continue;
                    }
                    if (from.Absorbed != null || from.MergedInto != null || to.Absorbed != null || to.MergedInto != null)
                    {
                        res.Notes.Add("Bỏ qua ghép \"" + raw + "\": một trong hai ô đã ghép (mỗi ô ghép tối đa 2 ô lưới).");
                        continue;
                    }
                    to.Absorbed = from;
                    from.MergedInto = to;
                }
            }

            // 2b) Tự động ghép ô lẻ nhỏ vào ô kề (mỗi ô nhận tối đa 1 ô lẻ để đa giác ghép là cắt của hình chữ nhật 2 ô)
            if (mergeBelowPercent.HasValue && mergeBelowPercent.Value > 0)
            {
                double limit = fullArea * mergeBelowPercent.Value / 100.0;
                var small = pieces.Values.Where(p => !p.Full && p.Area < limit && p.MergedInto == null && p.Absorbed == null).OrderBy(p => p.Area).ToList();
                var smallSet = new HashSet<(int, int)>(small.Select(p => (p.I, p.J)));
                foreach (var sp in small)
                {
                    Piece? best = null;
                    int bestTouch = 0;
                    foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        if (!pieces.TryGetValue((sp.I + di, sp.J + dj), out var nb)) continue;
                        if (smallSet.Contains((nb.I, nb.J)) || nb.Absorbed != null || nb.MergedInto != null) continue;
                        int touch = SharedEdgeInside(poly, grid, sp.I, sp.J, di, dj);
                        if (touch == 0) continue;
                        if (best == null || touch > bestTouch || (touch == bestTouch && nb.Area > best.Area)) { best = nb; bestTouch = touch; }
                    }
                    if (best == null) continue;
                    best.Absorbed = sp;
                    sp.MergedInto = best;
                }
            }

            // 3) Tính từng ô
            int missing = 0, byVertexCount = 0;
            foreach (var p in pieces.Values.OrderByDescending(p => p.J).ThenBy(p => p.I))
            {
                if (p.MergedInto != null) continue;
                int i = p.I, j = p.J;
                var corners = new[] { Node(i, j), Node(i + 1, j), Node(i + 1, j + 1), Node(i, j + 1) };
                var cell = new GridCell
                {
                    Name = grid.Name(i, j),
                    I = i,
                    J = j,
                    Area = p.Area,
                    Status = p.Full ? CellStatus.Day : CellStatus.Le,
                    CornerHeights = corners.Select(c => c.Height).ToList(),
                };
                cell.DesignSlopePercent = SlopePercent(corners.Select(c => c.DesignZ).ToArray(), a, out _);

                List<Pt2> outline = p.Polygon;
                if (p.Absorbed != null)
                {
                    var q = p.Absorbed;
                    cell.Merged = true;
                    cell.MergedFrom.Add(grid.Name(q.I, q.J));
                    cell.Area += q.Area;
                    cell.Status = CellStatus.Le;
                    int i0 = Math.Min(i, q.I), j0 = Math.Min(j, q.J), i1 = Math.Max(i, q.I) + 1, j1 = Math.Max(j, q.J) + 1;
                    var rect = new[]
                    {
                        new Pt2(grid.NodeX(i0), grid.NodeY(j0)), new Pt2(grid.NodeX(i1), grid.NodeY(j0)),
                        new Pt2(grid.NodeX(i1), grid.NodeY(j1)), new Pt2(grid.NodeX(i0), grid.NodeY(j1)),
                    };
                    outline = Polygon2D.ClipByConvex(poly, rect);
                }

                var lp = Polygon2D.LabelPoint(CleanRing(outline));
                cell.LabelX = lp.X;
                cell.LabelY = lp.Y;
                var ordered = OrderClockwiseFromTopLeft(CleanRing(outline), grid.NodeX(i), grid.NodeY(j + 1));
                cell.Vertices = ordered.Select(Vertex).ToList();

                bool cornersOk = corners.All(c => c.Height.HasValue);
                bool vertsOk = cell.Vertices.All(v => v.ExistingZ.HasValue && v.DesignZ.HasValue);
                var absorbedCorners = p.Absorbed == null ? null
                    : new[] { Node(p.Absorbed.I, p.Absorbed.J), Node(p.Absorbed.I + 1, p.Absorbed.J), Node(p.Absorbed.I + 1, p.Absorbed.J + 1), Node(p.Absorbed.I, p.Absorbed.J + 1) };
                bool absorbedOk = absorbedCorners == null || absorbedCorners.All(c => c.Height.HasValue);

                // Ô lẻ có góc lưới nằm ngoài mặt (mặt TK/TN chỉ phủ tới ranh lô): không nội suy từ 4 góc được,
                // tính theo cao độ thật tại các đỉnh của phần ô trong ranh (tam giác hóa, h tuyến tính trên từng tam giác).
                bool byVertices = method != GridVolumeMethod.DaGiac && (!cornersOk || !absorbedOk) && vertsOk;
                if (byVertices)
                {
                    var parts = new List<(Piece P, GridNode[]? C)> { (p, null) };
                    if (p.Absorbed != null) parts.Add((p.Absorbed, null));
                    double vc = 0, vf = 0, ac = 0, af = 0;
                    bool ok = true;
                    foreach (var (pc, _) in parts)
                        ok &= VertexTriangles(poly, grid, pc.I, pc.J, Vertex, ref vc, ref vf, ref ac, ref af);
                    if (ok)
                    {
                        double sumA = ac + af;
                        if (sumA > 0 && Math.Abs(sumA - cell.Area) > cell.Area * 1e-6) { ac *= cell.Area / sumA; af *= cell.Area / sumA; }
                        cell.FillArea = af <= cell.Area * 1e-9 ? 0 : af;
                        cell.CutArea = ac <= cell.Area * 1e-9 ? 0 : ac;
                        var hv2 = cell.Vertices.Select(v => (new Pt2(v.X, v.Y), v.DesignZ!.Value - v.ExistingZ!.Value)).ToList();
                        cell.FillVertexCount = cell.FillArea > 0 ? Math.Max(3, SplitByHeight(hv2, true).Count) : 0;
                        cell.CutVertexCount = cell.CutArea > 0 ? Math.Max(3, SplitByHeight(hv2, false).Count) : 0;
                        cell.Fill = vf;
                        cell.Cut = vc;
                        cell.Net = vf - vc;
                        cell.MeanHeight = cell.Area > 0 ? cell.Net / cell.Area : (double?)null;
                        cell.FillMeanHeight = cell.FillArea > 0 ? vf / cell.FillArea : (double?)null;
                        cell.CutMeanHeight = cell.CutArea > 0 ? vc / cell.CutArea : (double?)null;
                        res.ComputedArea += cell.Area;
                        res.Cells.Add(cell);
                        byVertexCount++;
                        continue;
                    }
                }

                if (!vertsOk || (method != GridVolumeMethod.DaGiac && (!cornersOk || !absorbedOk)))
                {
                    cell.Status = CellStatus.ThieuCaoDo;
                    missing++;
                    res.Cells.Add(cell);
                    continue;
                }

                if (cornersOk) cell.MeanHeight = corners.Average(c => c.Height!.Value);

                // Chia đắp/đào theo đường h = 0 trên đa giác ô
                var hv = cell.Vertices.Select(v => (new Pt2(v.X, v.Y), v.DesignZ!.Value - v.ExistingZ!.Value)).ToList();
                var fillPart = SplitByHeight(hv, true);
                var cutPart = SplitByHeight(hv, false);
                bool allZero = hv.All(t => Math.Abs(t.Item2) < 1e-12);
                double sFill = fillPart.Count >= 3 && (allZero || fillPart.Any(t => t.Item2 > 0)) ? Polygon2D.Area(fillPart.Select(t => t.Item1).ToList()) : 0;
                double sCut = cutPart.Count >= 3 && cutPart.Any(t => t.Item2 < 0) ? Polygon2D.Area(cutPart.Select(t => t.Item1).ToList()) : 0;
                if (sFill <= cell.Area * 1e-9) { sFill = 0; fillPart.Clear(); }
                if (sCut <= cell.Area * 1e-9) { sCut = 0; cutPart.Clear(); }
                // Diện tích các phần khớp đúng diện tích ô (sai số do cạnh suy biến của ranh lõm)
                double sum = sFill + sCut;
                if (sum > 0 && Math.Abs(sum - cell.Area) > cell.Area * 1e-6)
                {
                    sFill *= cell.Area / sum;
                    sCut *= cell.Area / sum;
                }
                cell.FillArea = sFill;
                cell.CutArea = sCut;
                cell.FillVertexCount = fillPart.Count;
                cell.CutVertexCount = cutPart.Count;

                double cut = 0, fill = 0;
                switch (method)
                {
                    case GridVolumeMethod.DaGiac:
                        if (sFill > 0) fill = sFill * fillPart.Average(t => t.Item2);
                        if (sCut > 0) cut = sCut * -cutPart.Average(t => t.Item2);
                        break;
                    case GridVolumeMethod.OVuong:
                        PieceSquare(corners, a, p.Area / fullArea, ref cut, ref fill);
                        if (absorbedCorners != null) PieceSquare(absorbedCorners, a, p.Absorbed!.Area / fullArea, ref cut, ref fill);
                        break;
                    default:
                        double aCut = 0, aFill = 0;
                        PieceTriangle(poly, grid, p, corners, ref cut, ref fill, ref aCut, ref aFill);
                        if (absorbedCorners != null) PieceTriangle(poly, grid, p.Absorbed!, absorbedCorners, ref cut, ref fill, ref aCut, ref aFill);
                        // Tam giác: diện tích đắp/đào lấy chính xác từ mặt h tuyến tính từng tam giác
                        bool flat = aCut + aFill <= cell.Area * 1e-9;
                        if (aFill <= cell.Area * 1e-9) aFill = 0;
                        if (aCut <= cell.Area * 1e-9) aCut = 0;
                        sFill = flat ? cell.Area : aFill;
                        sCut = flat ? 0 : aCut;
                        cell.FillArea = sFill;
                        cell.CutArea = sCut;
                        if (sFill > 0 && cell.FillVertexCount == 0) cell.FillVertexCount = fillPart.Count > 0 ? fillPart.Count : cell.Vertices.Count;
                        if (sFill <= 0) cell.FillVertexCount = 0;
                        if (sCut > 0 && cell.CutVertexCount == 0) cell.CutVertexCount = cutPart.Count > 0 ? cutPart.Count : cell.Vertices.Count;
                        if (sCut <= 0) cell.CutVertexCount = 0;
                        break;
                }
                cell.Fill = fill;
                cell.Cut = cut;
                cell.Net = fill - cut;
                cell.FillMeanHeight = sFill > 0 ? fill / sFill : (double?)null;
                cell.CutMeanHeight = sCut > 0 ? cut / sCut : (double?)null;
                res.ComputedArea += cell.Area;
                res.Cells.Add(cell);
            }

            res.Nodes = nodes.Values.OrderBy(n => n.J).ThenBy(n => n.I).ToList();
            res.TotalCut = res.Cells.Sum(c => c.Cut);
            res.TotalFill = res.Cells.Sum(c => c.Fill);
            res.TotalCutArea = res.Cells.Sum(c => c.CutArea);
            res.TotalFillArea = res.Cells.Sum(c => c.FillArea);
            res.Balance = res.TotalFill - res.TotalCut;
            if (byVertexCount > 0)
                res.Notes.Add(byVertexCount + " ô lẻ có góc lưới nằm ngoài mặt (mặt chỉ phủ tới ranh): tính theo cao độ thật tại các đỉnh trong ranh.");
            if (missing > 0)
                res.Notes.Add(missing + " ô thiếu cao độ ở đỉnh (nằm ngoài phạm vi mặt tự nhiên/thiết kế), không tính khối lượng. "
                              + "Mở rộng mặt hoặc thu hẹp ranh giới.");
            if (method == GridVolumeMethod.OVuong && res.Cells.Any(c => c.Status == CellStatus.Le))
                res.Notes.Add("Ô lẻ (bị ranh giới cắt) tính theo tỉ lệ diện tích, dùng chiều cao 4 góc của ô đầy đủ.");
            int merged = res.Cells.Count(c => c.Merged);
            if (merged > 0) res.Notes.Add(merged + " Ô GHÉP (ô lẻ ghép vào ô kề"
                                          + (mergeBelowPercent.HasValue && mergeBelowPercent.Value > 0
                                              ? ", tự động khi < " + mergeBelowPercent.Value.ToString("0.##", CultureInfo.InvariantCulture) + "% ô đầy" : string.Empty)
                                          + ").");
            return res;
        }

        private sealed class Piece
        {
            public Piece(int i, int j, List<Pt2> polygon, double area, bool full) { I = i; J = j; Polygon = polygon; Area = area; Full = full; }
            public int I { get; }
            public int J { get; }
            public List<Pt2> Polygon { get; }
            public double Area { get; }
            public bool Full { get; }
            public Piece? Absorbed { get; set; }
            public Piece? MergedInto { get; set; }
        }

        private static Pt2[] Square(GridDefinition g, int i, int j)
        {
            double x0 = g.NodeX(i), y0 = g.NodeY(j), x1 = g.NodeX(i + 1), y1 = g.NodeY(j + 1);
            return new[] { new Pt2(x0, y0), new Pt2(x1, y0), new Pt2(x1, y1), new Pt2(x0, y1) };
        }

        /// <summary>Số điểm mẫu (trong 9) trên cạnh chung của ô (i, j) và ô kề (i+di, j+dj) nằm trong ranh.</summary>
        private static int SharedEdgeInside(IReadOnlyList<Pt2> poly, GridDefinition g, int i, int j, int di, int dj)
        {
            Pt2 p1, p2;
            if (di != 0)
            {
                double x = di > 0 ? g.NodeX(i + 1) : g.NodeX(i);
                p1 = new Pt2(x, g.NodeY(j)); p2 = new Pt2(x, g.NodeY(j + 1));
            }
            else
            {
                double y = dj > 0 ? g.NodeY(j + 1) : g.NodeY(j);
                p1 = new Pt2(g.NodeX(i), y); p2 = new Pt2(g.NodeX(i + 1), y);
            }
            int n = 0;
            for (int k = 1; k <= 9; k++)
            {
                double t = k / 10.0;
                if (Polygon2D.Contains(poly, p1.X + ((p2.X - p1.X) * t), p1.Y + ((p2.Y - p1.Y) * t))) n++;
            }
            return n;
        }

        private static void PieceSquare(GridNode[] corners, double a, double ratio, ref double cut, ref double fill)
        {
            SquareVolume(corners.Select(c => c.Height!.Value).ToArray(), a, out double c, out double f);
            cut += c * ratio;
            fill += f * ratio;
        }

        private static void PieceTriangle(IReadOnlyList<Pt2> poly, GridDefinition g, Piece p, GridNode[] corners,
                                          ref double cut, ref double fill, ref double aCut, ref double aFill)
        {
            double[] h = corners.Select(c => c.Height!.Value).ToArray();
            TriangleMethod(poly, p.Full ? null : poly, g.NodeX(p.I), g.NodeY(p.J), g.CellSize, h, out double c, out double f, out double ac, out double af);
            cut += c;
            fill += f;
            aCut += ac;
            aFill += af;
        }

        /// <summary>Bỏ đỉnh trùng liên tiếp và đỉnh thẳng hàng (trên cùng một cạnh).</summary>
        internal static List<Pt2> CleanRing(IReadOnlyList<Pt2> ring)
        {
            var pts = new List<Pt2>();
            foreach (var p in ring)
                if (pts.Count == 0 || Dist(pts[pts.Count - 1], p) > 1e-7) pts.Add(p);
            if (pts.Count > 1 && Dist(pts[0], pts[pts.Count - 1]) <= 1e-7) pts.RemoveAt(pts.Count - 1);
            bool changed = true;
            while (changed && pts.Count > 3)
            {
                changed = false;
                for (int k = 0; k < pts.Count && pts.Count > 3; k++)
                {
                    Pt2 a = pts[(k + pts.Count - 1) % pts.Count], b = pts[k], c = pts[(k + 1) % pts.Count];
                    double cross = ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
                    double len = Math.Max(Dist(a, c), 1e-12);
                    if (Math.Abs(cross) / len <= 1e-7)
                    {
                        pts.RemoveAt(k);
                        changed = true;
                        break;
                    }
                }
            }
            return pts;
        }

        private static double Dist(Pt2 a, Pt2 b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

        /// <summary>Sắp đỉnh theo chiều kim đồng hồ, bắt đầu ở đỉnh gần góc trên trái ô (x0, yTop) nhất (như bảng mẫu).</summary>
        internal static List<Pt2> OrderClockwiseFromTopLeft(List<Pt2> ring, double x0, double yTop)
        {
            var pts = new List<Pt2>(ring);
            if (Polygon2D.SignedArea(pts) > 0) pts.Reverse();
            int start = 0;
            double best = double.MaxValue;
            for (int k = 0; k < pts.Count; k++)
            {
                double d = ((pts[k].X - x0) * (pts[k].X - x0)) + ((pts[k].Y - yTop) * (pts[k].Y - yTop));
                if (d < best - 1e-9) { best = d; start = k; }
            }
            var res = new List<Pt2>(pts.Count);
            for (int k = 0; k < pts.Count; k++) res.Add(pts[(start + k) % pts.Count]);
            return res;
        }

        /// <summary>
        /// Phần đa giác có h ≥ 0 (positive) hoặc h ≤ 0, h nội suy tuyến tính trên cạnh; điểm cắt h = 0 được thêm vào.
        /// </summary>
        internal static List<(Pt2, double)> SplitByHeight(IReadOnlyList<(Pt2, double)> ring, bool positive)
        {
            var output = new List<(Pt2, double)>();
            int n = ring.Count;
            for (int k = 0; k < n; k++)
            {
                var cur = ring[k];
                var prev = ring[(k + n - 1) % n];
                double hc = positive ? cur.Item2 : -cur.Item2, hp = positive ? prev.Item2 : -prev.Item2;
                bool curIn = hc >= 0, prevIn = hp >= 0;
                if (curIn != prevIn && hc != 0 && hp != 0)
                {
                    double t = hp / (hp - hc);
                    var x = new Pt2(prev.Item1.X + ((cur.Item1.X - prev.Item1.X) * t), prev.Item1.Y + ((cur.Item1.Y - prev.Item1.Y) * t));
                    output.Add((x, 0.0));
                }
                if (curIn) output.Add(cur);
            }
            // Bỏ đỉnh trùng liên tiếp (điểm cắt trùng đỉnh có h = 0)
            var clean = new List<(Pt2, double)>();
            foreach (var p in output)
                if (clean.Count == 0 || Dist(clean[clean.Count - 1].Item1, p.Item1) > 1e-9) clean.Add(p);
            if (clean.Count > 1 && Dist(clean[0].Item1, clean[clean.Count - 1].Item1) <= 1e-9) clean.RemoveAt(clean.Count - 1);
            return clean.Count >= 3 ? clean : new List<(Pt2, double)>();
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
                                           double[] h, out double cut, out double fill, out double aCut, out double aFill)
        {
            cut = fill = aCut = aFill = 0;
            var p = new[] { new Pt2(x0, y0), new Pt2(x0 + a, y0), new Pt2(x0 + a, y0 + a), new Pt2(x0, y0 + a) };
            var tris = new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 3 } };
            foreach (var t in tris)
            {
                Pt2 A = p[t[0]], B = p[t[1]], C = p[t[2]];
                double hA = h[t[0]], hB = h[t[1]], hC = h[t[2]];
                if (clip == null)
                {
                    double at = Polygon2D.Area(new[] { A, B, C });
                    TriangleVolume(at, hA, hB, hC, out double c, out double f);
                    TriangleAreas(at, hA, hB, hC, out double ac, out double af);
                    cut += c; fill += f; aCut += ac; aFill += af;
                    continue;
                }
                var part = Polygon2D.ClipByConvex(clip, new[] { A, B, C });
                if (part.Count < 3) continue;
                // Mặt phẳng h(x,y) của tam giác gốc. Phần cắt từ ranh lõm có thể là đa giác lõm (hoặc có cạnh suy biến
                // nối hai mảnh), nên KHÔNG chia quạt từ một đỉnh (sẽ tính dư diện tích). Chia phần theo đường h = 0 rồi
                // dùng tích phân chính xác của hàm tuyến tính: V = |S| × h(trọng tâm), đúng với mọi đa giác đơn.
                Func<Pt2, double> hf = Plane(A, B, C, hA, hB, hC);
                var ring = part.Select(q => (q, hf(q))).ToList();
                foreach (bool positive in new[] { true, false })
                {
                    var side = SplitByHeight(ring, positive);
                    if (side.Count < 3) continue;
                    // Phần h ≡ 0 chỉ tính vào phía đắp (diện tích), tránh đếm hai lần
                    if (!positive && !side.Any(t => t.Item2 < -1e-12)) continue;
                    if (positive && side.Any(t => t.Item2 < -1e-12)) continue;
                    var pts = side.Select(t => t.Item1).ToList();
                    double ar = Polygon2D.Area(pts);
                    if (ar <= 1e-12) continue;
                    double hm = hf(Polygon2D.Centroid(pts));
                    if (positive) { fill += ar * Math.Max(0, hm); aFill += ar; }
                    else { cut += ar * Math.Max(0, -hm); aCut += ar; }
                }
            }
        }

        /// <summary>
        /// Bọc hàm lấy cao độ: điểm bị báo ngoài mặt thì thử 8 hướng quanh điểm ở bán kính 1 mm và 5 mm
        /// (điểm nằm đúng trên biên mặt TIN, sai số số học). Xa hơn vẫn trả null.
        /// </summary>
        internal static ElevationSampler Tolerant(ElevationSampler s)
        {
            double[] radii = { 0.001, 0.005 };
            return (x, y) =>
            {
                var z = s(x, y);
                if (z.HasValue) return z;
                foreach (double r in radii)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        double t = k * Math.PI / 4;
                        z = s(x + (r * Math.Cos(t)), y + (r * Math.Sin(t)));
                        if (z.HasValue) return z;
                    }
                }
                return null;
            };
        }

        /// <summary>
        /// Phần ô (i, j) trong ranh, chia theo đường chéo dưới trái – trên phải như cách Tam giác, mỗi phần tam giác hóa
        /// (cắt tai, chịu được đa giác lõm) và lấy cao độ thật tại từng đỉnh; h tuyến tính trên mỗi tam giác.
        /// Trả false nếu có đỉnh thiếu cao độ hoặc tam giác hóa không khớp diện tích.
        /// </summary>
        private static bool VertexTriangles(IReadOnlyList<Pt2> poly, GridDefinition g, int i, int j, Func<Pt2, CellVertex> vertex,
                                            ref double cut, ref double fill, ref double aCut, ref double aFill)
        {
            double x0 = g.NodeX(i), y0 = g.NodeY(j), a = g.CellSize;
            var sq = new[] { new Pt2(x0, y0), new Pt2(x0 + a, y0), new Pt2(x0 + a, y0 + a), new Pt2(x0, y0 + a) };
            foreach (var tri in new[] { new[] { sq[0], sq[1], sq[2] }, new[] { sq[0], sq[2], sq[3] } })
            {
                var part = Polygon2D.ClipByConvex(poly, tri);
                if (part.Count < 3) continue;
                double partArea = Polygon2D.Area(part);
                if (partArea <= a * a * 1e-9) continue;
                var ring = CleanRing(part);
                double sumT = 0;
                foreach (var (A, B, C) in EarClip(ring))
                {
                    var va = vertex(A); var vb = vertex(B); var vc = vertex(C);
                    if (!va.ExistingZ.HasValue || !va.DesignZ.HasValue || !vb.ExistingZ.HasValue || !vb.DesignZ.HasValue
                        || !vc.ExistingZ.HasValue || !vc.DesignZ.HasValue) return false;
                    double at = Polygon2D.Area(new[] { A, B, C });
                    if (at <= 1e-12) continue;
                    double hA = va.DesignZ!.Value - va.ExistingZ!.Value, hB = vb.DesignZ!.Value - vb.ExistingZ!.Value, hC = vc.DesignZ!.Value - vc.ExistingZ!.Value;
                    TriangleVolume(at, hA, hB, hC, out double c, out double f);
                    TriangleAreas(at, hA, hB, hC, out double ac, out double af);
                    cut += c; fill += f; aCut += ac; aFill += af;
                    sumT += at;
                }
                if (Math.Abs(sumT - partArea) > Math.Max(1e-6, partArea * 1e-4)) return false;
            }
            return true;
        }

        /// <summary>Tam giác hóa đa giác đơn (lồi hoặc lõm) bằng cắt tai. Đỉnh suy biến (thẳng hàng) bị bỏ qua.</summary>
        public static List<(Pt2, Pt2, Pt2)> EarClip(IReadOnlyList<Pt2> ring)
        {
            var res = new List<(Pt2, Pt2, Pt2)>();
            var pts = new List<Pt2>(ring);
            if (pts.Count < 3) return res;
            if (Polygon2D.SignedArea(pts) < 0) pts.Reverse(); // ngược chiều kim đồng hồ
            int guard = pts.Count * pts.Count + 10;
            while (pts.Count > 3 && guard-- > 0)
            {
                bool cutOne = false;
                for (int k = 0; k < pts.Count; k++)
                {
                    Pt2 a = pts[(k + pts.Count - 1) % pts.Count], b = pts[k], c = pts[(k + 1) % pts.Count];
                    double cross = ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
                    if (Math.Abs(cross) <= 1e-12) { pts.RemoveAt(k); cutOne = true; break; } // thẳng hàng / suy biến
                    if (cross < 0) continue; // đỉnh lõm
                    bool inside = false;
                    for (int m = 0; m < pts.Count && !inside; m++)
                    {
                        var q = pts[m];
                        if (Dist(q, a) < 1e-9 || Dist(q, b) < 1e-9 || Dist(q, c) < 1e-9) continue;
                        inside = InTriangle(q, a, b, c);
                    }
                    if (inside) continue;
                    res.Add((a, b, c));
                    pts.RemoveAt(k);
                    cutOne = true;
                    break;
                }
                if (!cutOne) break; // đa giác tự cắt: phần còn lại không tam giác hóa được (bên gọi kiểm diện tích)
            }
            if (pts.Count == 3) res.Add((pts[0], pts[1], pts[2]));
            return res;
        }

        private static bool InTriangle(Pt2 p, Pt2 a, Pt2 b, Pt2 c)
        {
            double d1 = ((p.X - b.X) * (a.Y - b.Y)) - ((a.X - b.X) * (p.Y - b.Y));
            double d2 = ((p.X - c.X) * (b.Y - c.Y)) - ((b.X - c.X) * (p.Y - c.Y));
            double d3 = ((p.X - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (p.Y - a.Y));
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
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
        /// Diện tích phần h &lt; 0 (đào) và h &gt; 0 (đắp) của tam giác diện tích S, h tuyến tính.
        /// Phần quanh đỉnh lẻ dấu: S·hl²/((hl+hb)(hl+hc)). Phần h = 0 tính vào đắp.
        /// </summary>
        public static void TriangleAreas(double area, double h1, double h2, double h3, out double cutArea, out double fillArea)
        {
            int pos = (h1 > 0 ? 1 : 0) + (h2 > 0 ? 1 : 0) + (h3 > 0 ? 1 : 0);
            int neg = (h1 < 0 ? 1 : 0) + (h2 < 0 ? 1 : 0) + (h3 < 0 ? 1 : 0);
            if (neg == 0) { fillArea = area; cutArea = 0; return; }
            if (pos == 0) { cutArea = area; fillArea = 0; return; }
            double[] hs = { h1, h2, h3 };
            bool lonePositive = pos == 1;
            int lone = Array.FindIndex(hs, v => lonePositive ? v > 0 : v < 0);
            double hl = Math.Abs(hs[lone]), hb = Math.Abs(hs[(lone + 1) % 3]), hc = Math.Abs(hs[(lone + 2) % 3]);
            double aLone = area * hl * hl / ((hl + hb) * (hl + hc));
            if (lonePositive) { fillArea = aLone; cutArea = area - aLone; }
            else { cutArea = aLone; fillArea = area - aLone; }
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
        /// Bảng thống kê chi tiết theo mẫu của đơn vị: sheet mang tên khu, tiêu đề "BẢNG THỐNG KÊ CHI TIẾT: &lt;tên&gt;",
        /// cột Ô LƯỚI (Tên ô, Loại ô) · CAO ĐỘ ĐỈNH Ô (Đỉnh 1..n, mỗi đỉnh CDTN/CDTK) · S/CĐ TB/V Đắp · S/CĐ TB/V Đào ·
        /// GHI CHÚ (Ô Đào, Ô Đắp = số đỉnh của phần đào/đắp), cuối bảng khối TỔNG dùng công thức SUM.
        /// Số làm tròn 2 chữ số khi ghi (như mẫu). Số cột đỉnh = max(5, số đỉnh lớn nhất).
        /// </summary>
        public static XlsxWorkbook ToWorkbook(GridVolumeResult r, string? areaName = null, int decimals = 2)
        {
            var wb = new XlsxWorkbook();
            AddDetailSheet(wb, r, areaName, decimals);
            return wb;
        }

        /// <summary>Thêm sheet "BẢNG THỐNG KÊ CHI TIẾT" của một lô vào sổ có sẵn (dùng cho xuất nhiều lô).</summary>
        public static XlsxSheet AddDetailSheet(XlsxWorkbook wb, GridVolumeResult r, string? areaName = null, int decimals = 2)
        {
            if (wb == null) throw new ArgumentNullException(nameof(wb));
            if (r == null) throw new ArgumentNullException(nameof(r));
            if (decimals < 0 || decimals > 6) throw new ArgumentOutOfRangeException(nameof(decimals), "Số chữ số thập phân 0..6.");
            string name = string.IsNullOrWhiteSpace(areaName) ? r.AreaName : areaName!.Trim();
            if (string.IsNullOrWhiteSpace(name)) name = "SAN_NEN";
            string fmt = NumberFormat(decimals);
            var sh = wb.AddSheet(name);
            sh.Landscape = true;
            sh.FitToWidth = true;
            sh.FreezeRows = 4;
            sh.PrintTitleRows = 4;

            var cells = r.Cells.OrderByDescending(c => c.J).ThenBy(c => c.I).ToList();
            int nv = Math.Max(5, cells.Count == 0 ? 0 : cells.Max(c => c.Vertices.Count));
            int cV = 2, cBase = 2 + (2 * nv);
            int cSFill = cBase, cHFill = cBase + 1, cVFill = cBase + 2, cSCut = cBase + 3, cHCut = cBase + 4, cVCut = cBase + 5;
            int cNoteCut = cBase + 6, cNoteFill = cBase + 7, last = cNoteFill;

            var thin = XlsxStyle.Default.WithAlign(XlsxHAlign.Center, true).WithBorder(XlsxBorderStyle.Thin);
            var title = XlsxStyle.Default.WithFont(20, true).WithAlign(XlsxHAlign.Center).WithBorder(XlsxBorderStyle.Thin);
            var h13 = thin.WithFont(13, true);
            var h11 = thin.WithFont(11, true);

            sh.Merge(0, 0, 0, last, "BẢNG THỐNG KÊ CHI TIẾT: " + name, title);
            sh.RowHeights[0] = 30;
            sh.Merge(1, 0, 2, 1, "Ô LƯỚI", h13);
            sh.SetCell(3, 0, "Tên ô", h11);
            sh.SetCell(3, 1, "Loại ô", h11);
            sh.Merge(1, cV, 1, cBase - 1, "CAO ĐỘ ĐỈNH Ô", h13);
            for (int k = 0; k < nv; k++)
            {
                int c = cV + (2 * k);
                sh.Merge(2, c, 2, c + 1, "Đỉnh " + (k + 1).ToString(CultureInfo.InvariantCulture), h11);
                sh.SetCell(3, c, "CDTN", h11);
                sh.SetCell(3, c + 1, "CDTK", h11);
            }
            sh.Merge(1, cSFill, 3, cSFill, "S Đắp \n (M2)", h13);
            sh.Merge(1, cHFill, 3, cHFill, "CĐ TB ĐẮP \n(M)", h13);
            sh.Merge(1, cVFill, 3, cVFill, "V Đắp \n (M3)", h13);
            sh.Merge(1, cSCut, 3, cSCut, "S Đào \n(M2)", h13);
            sh.Merge(1, cHCut, 3, cHCut, "CĐ TB Đào \n (M)", h13);
            sh.Merge(1, cVCut, 3, cVCut, "V Đào \n(M3)", h13);
            sh.Merge(1, cNoteCut, 1, cNoteFill, "GHI CHÚ", h13);
            sh.Merge(2, cNoteCut, 3, cNoteCut, "Ô Đào", h13);
            sh.Merge(2, cNoteFill, 3, cNoteFill, "Ô Đắp", h13);
            for (int rr = 1; rr <= 3; rr++) sh.RowHeights[rr] = 20;

            sh.ColumnWidths[0] = 15.71;
            sh.ColumnWidths[1] = 10;
            for (int c = cV; c < cBase; c++) sh.ColumnWidths[c] = 8.43;
            sh.ColumnWidths[cSFill] = 11; sh.ColumnWidths[cHFill] = 11; sh.ColumnWidths[cVFill] = 11;
            sh.ColumnWidths[cSCut] = 11; sh.ColumnWidths[cHCut] = 11; sh.ColumnWidths[cVCut] = 11;
            sh.ColumnWidths[cNoteCut] = 10; sh.ColumnWidths[cNoteFill] = 10;

            int first = 4, lastRow = first + cells.Count - 1;
            XlsxStyle Data(int row, int col, bool bold)
            {
                var d = XlsxBorderStyle.Dotted;
                var t = XlsxBorderStyle.Thin;
                return XlsxStyle.Default.WithFont(11, bold).WithAlign(XlsxHAlign.Center, true).WithFormat(col >= 2 ? fmt : null)
                    .WithBorder(col == 0 ? t : d, col == last ? t : d, row == first ? t : d, row == lastRow ? t : d);
            }
            object? R2(double? v) => v.HasValue ? (object)Math.Round(v.Value, decimals, MidpointRounding.AwayFromZero) : null;

            for (int k = 0; k < cells.Count; k++)
            {
                var c = cells[k];
                int row = first + k;
                sh.RowHeights[row] = 20;
                for (int col = 0; col <= last; col++) sh.SetCell(row, col, null, Data(row, col, col == 0));
                sh.SetCell(row, 0, c.Name, Data(row, 0, true));
                sh.SetCell(row, 1, c.Merged ? "Ô GHÉP" : "Ô ĐƠN", Data(row, 1, false));
                for (int v = 0; v < c.Vertices.Count; v++)
                {
                    sh.SetCell(row, cV + (2 * v), R2(c.Vertices[v].ExistingZ), Data(row, cV + (2 * v), false));
                    sh.SetCell(row, cV + (2 * v) + 1, R2(c.Vertices[v].DesignZ), Data(row, cV + (2 * v) + 1, false));
                }
                if (c.Status == CellStatus.ThieuCaoDo)
                {
                    sh.SetCell(row, cNoteCut, "Thiếu cao độ", Data(row, cNoteCut, false));
                    continue;
                }
                if (c.FillVertexCount > 0)
                {
                    sh.SetCell(row, cSFill, R2(c.FillArea), Data(row, cSFill, false));
                    sh.SetCell(row, cHFill, R2(c.FillMeanHeight ?? 0), Data(row, cHFill, false));
                    sh.SetCell(row, cVFill, R2(c.Fill), Data(row, cVFill, false));
                    sh.SetCell(row, cNoteFill, c.FillVertexCount.ToString(CultureInfo.InvariantCulture) + " Đỉnh", Data(row, cNoteFill, false));
                }
                if (c.CutVertexCount > 0)
                {
                    sh.SetCell(row, cSCut, R2(c.CutArea), Data(row, cSCut, false));
                    sh.SetCell(row, cHCut, R2(c.CutMeanHeight ?? 0), Data(row, cHCut, false));
                    sh.SetCell(row, cVCut, R2(c.Cut), Data(row, cVCut, false));
                    sh.SetCell(row, cNoteCut, c.CutVertexCount.ToString(CultureInfo.InvariantCulture) + " Đỉnh", Data(row, cNoteCut, false));
                }
            }

            // Khối TỔNG (công thức SUM, kèm giá trị tính sẵn từ số đã làm tròn)
            int tr = lastRow + 2;
            var tot = h11;
            sh.SetCell(tr, 0, "TỔNG", tot);
            string Range(int col) => XlsxWorkbook.ColumnName(col) + (first + 1).ToString(CultureInfo.InvariantCulture) + ":"
                                     + XlsxWorkbook.ColumnName(col) + (Math.Max(lastRow, first) + 1).ToString(CultureInfo.InvariantCulture);
            double SumRounded(Func<GridCell, double> f, Func<GridCell, bool> has)
                => cells.Where(c => c.Status != CellStatus.ThieuCaoDo && has(c)).Sum(c => Math.Round(f(c), decimals, MidpointRounding.AwayFromZero));
            var totals = new (string Label, int Col, double Value)[]
            {
                ("S Đắp (m2)", cSFill, SumRounded(c => c.FillArea, c => c.FillVertexCount > 0)),
                ("V Đắp (m3)", cVFill, SumRounded(c => c.Fill, c => c.FillVertexCount > 0)),
                ("S Đào (m2)", cSCut, SumRounded(c => c.CutArea, c => c.CutVertexCount > 0)),
                ("V Đào (m3)", cVCut, SumRounded(c => c.Cut, c => c.CutVertexCount > 0)),
            };
            for (int k = 0; k < totals.Length; k++)
            {
                sh.SetCell(tr + 1 + k, 0, totals[k].Label, tot);
                sh.SetFormula(tr + 1 + k, 1, "=SUM(" + Range(totals[k].Col) + ")", Math.Round(totals[k].Value, decimals), tot.WithFormat(fmt));
            }
            return sh;
        }

        /// <summary>Mã định dạng số Excel theo số chữ số thập phân: 0 → "0", 2 → "0.00".</summary>
        public static string NumberFormat(int decimals) => decimals <= 0 ? "0" : "0." + new string('0', decimals);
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
                            CellName = grid.Name(i, j),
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
