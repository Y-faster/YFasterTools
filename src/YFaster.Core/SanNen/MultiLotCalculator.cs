using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YFaster.Core.Export;
using YFaster.Core.Geometry;

namespace YFaster.Core.SanNen
{
    /// <summary>Hình học và nguồn cao độ của một lô khi tính (đã đọc từ bản vẽ).</summary>
    public sealed class LotGeometry
    {
        public LotGeometry(SanNenLot lot, IReadOnlyList<Pt2> boundary, ElevationSampler design, string? designName = null)
        {
            Lot = lot ?? throw new ArgumentNullException(nameof(lot));
            Boundary = boundary ?? throw new ArgumentNullException(nameof(boundary));
            Design = design ?? throw new ArgumentNullException(nameof(design));
            DesignName = designName;
        }

        public SanNenLot Lot { get; }
        public IReadOnlyList<Pt2> Boundary { get; }
        public ElevationSampler Design { get; }
        public string? DesignName { get; }

        /// <summary>Độ dày bóc hữu cơ (m): mặt tự nhiên hạ xuống trước khi tính đào đắp.</summary>
        public double StripDepth { get; set; }

        /// <summary>Độ dày vét bùn (m), hạ tiếp sau bóc hữu cơ.</summary>
        public double MuckDepth { get; set; }
    }

    /// <summary>
    /// Khối lượng san nền nhiều lô trên một lưới chung có thể xoay. Mỗi lô cắt lưới theo ranh của nó và
    /// dùng mặt thiết kế riêng (hoặc mặt chung). Tính trong hệ lưới rồi đổi kết quả về tọa độ bản vẽ.
    /// </summary>
    public static class MultiLotCalculator
    {
        public static MultiLotResult Compute(SanNenSite site, IReadOnlyList<LotGeometry> lots, ElevationSampler existing)
        {
            if (site == null) throw new ArgumentNullException(nameof(site));
            if (lots == null || lots.Count == 0) throw new ArgumentException("Chưa có lô nào để tính.", nameof(lots));
            if (existing == null) throw new ArgumentNullException(nameof(existing));
            if (!(site.CellSize > 0)) throw new ArgumentException("Cạnh ô phải > 0.");
            var dup = lots.GroupBy(l => l.Lot.Name.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
            if (dup != null) throw new ArgumentException("Trùng tên lô: " + dup.Key);
            if (lots.Any(l => string.IsNullOrWhiteSpace(l.Lot.Name))) throw new ArgumentException("Có lô chưa đặt tên.");

            var frame = new GridFrame(site.BaseX, site.BaseY, site.GridAngleDeg);
            var local = lots.Select(l => frame.ToLocal(l.Boundary)).ToList();
            // Lưới chung phủ mọi lô; gốc bắt về bội số cạnh ô trong hệ lưới nên nút (0,0) = điểm gốc
            var grid = GridDefinition.Cover(local.SelectMany(p => p).ToList(), site.CellSize, true);

            ElevationSampler Wrap(ElevationSampler s) => (u, v) =>
            {
                var w = frame.ToWorld(u, v);
                return s(w.X, w.Y);
            };
            var existingLocal = Wrap(existing);

            var res = new MultiLotResult
            {
                CellSize = site.CellSize,
                GridAngleDeg = frame.AngleDeg,
                BaseX = frame.BaseX,
                BaseY = frame.BaseY,
                Columns = grid.Columns,
                Rows = grid.Rows,
                Method = site.Method,
                Decimals = site.Decimals,
            };

            for (int k = 0; k < lots.Count; k++)
            {
                var lg = lots[k];
                if (lg.StripDepth < 0 || lg.MuckDepth < 0) { res.Notes.Add("Lô " + lg.Lot.Name + ": độ dày bóc/vét phải ≥ 0."); continue; }
                // Bóc hữu cơ, vét bùn: đào đắp tính từ mặt tự nhiên sau khi bóc (hạ đều một lớp t), khối lượng bóc tính riêng
                double t = lg.StripDepth + lg.MuckDepth;
                ElevationSampler exLot = t > 0
                    ? (u, v) => { var z = existingLocal(u, v); return z.HasValue ? z.Value - t : (double?)null; }
                    : existingLocal;
                GridVolumeResult r;
                try
                {
                    r = GridVolumeCalculator.Compute(local[k], site.CellSize, true, site.Method, exLot, Wrap(lg.Design),
                                                     site.MergeBelowPercent, lg.Lot.Name.Trim(), lg.Lot.ManualMerges, grid);
                }
                catch (ArgumentException ex)
                {
                    res.Notes.Add("Lô " + lg.Lot.Name + ": " + ex.Message);
                    continue;
                }
                ToWorld(r, frame);
                r.DesignSurfaceName = lg.DesignName;
                r.StripDepth = lg.StripDepth;
                r.MuckDepth = lg.MuckDepth;
                r.StripVolume = r.ComputedArea * lg.StripDepth;
                r.MuckVolume = r.ComputedArea * lg.MuckDepth;
                if (t > 0)
                    r.Notes.Add("Cao độ tự nhiên trên block nút/bảng là sau bóc " + (lg.StripDepth + lg.MuckDepth).ToString("0.###", CultureInfo.InvariantCulture) + " m.");
                var zero = ZeroElevationCells(r);
                if (zero.Count > 0)
                    r.Notes.Add("CẢNH BÁO: " + zero.Count + " ô có đỉnh cao độ 0 trong khi mặt quanh đó cao hơn nhiều (thường do điểm/đường Z = 0 lẫn vào mặt): "
                                + string.Join(", ", zero.Take(10)) + (zero.Count > 10 ? ", …" : "") + ". Kiểm tra Definition của mặt.");
                foreach (var n in r.Notes) res.Notes.Add("Lô " + r.AreaName + ": " + n);
                res.Lots.Add(r);
            }

            res.TotalFillArea = res.Lots.Sum(l => l.TotalFillArea);
            res.TotalCutArea = res.Lots.Sum(l => l.TotalCutArea);
            res.TotalFill = res.Lots.Sum(l => l.TotalFill);
            res.TotalCut = res.Lots.Sum(l => l.TotalCut);
            res.Balance = res.TotalFill - res.TotalCut;
            res.TotalStrip = res.Lots.Sum(l => l.StripVolume);
            res.TotalMuck = res.Lots.Sum(l => l.MuckVolume);
            return res;
        }

        /// <summary>Đổi nút, đỉnh ô và điểm nhãn từ hệ lưới về tọa độ bản vẽ.</summary>
        private static void ToWorld(GridVolumeResult r, GridFrame f)
        {
            r.GridAngleDeg = f.AngleDeg;
            r.BaseX = f.BaseX;
            r.BaseY = f.BaseY;
            if (f.IsIdentity) return;
            foreach (var n in r.Nodes)
            {
                var w = f.ToWorld(n.X, n.Y);
                n.X = w.X; n.Y = w.Y;
            }
            var done = new HashSet<CellVertex>();
            foreach (var c in r.Cells)
            {
                var lp = f.ToWorld(c.LabelX, c.LabelY);
                c.LabelX = lp.X; c.LabelY = lp.Y;
                foreach (var v in c.Vertices)
                {
                    if (!done.Add(v)) continue; // đỉnh dùng chung giữa các ô (bộ nhớ đệm) chỉ đổi một lần
                    var w = f.ToWorld(v.X, v.Y);
                    v.X = w.X; v.Y = w.Y;
                }
            }
        }

        /// <summary>Đỉnh 4 góc ô (i, j) của lưới chung trong tọa độ bản vẽ: dưới trái, dưới phải, trên phải, trên trái.</summary>
        public static Pt2[] CellCorners(MultiLotResult r, int i, int j)
        {
            var f = new GridFrame(r.BaseX, r.BaseY, r.GridAngleDeg);
            double a = r.CellSize;
            double ox = OriginLocal(r).X, oy = OriginLocal(r).Y;
            double u0 = ox + (i * a), v0 = oy + (j * a);
            return new[] { f.ToWorld(u0, v0), f.ToWorld(u0 + a, v0), f.ToWorld(u0 + a, v0 + a), f.ToWorld(u0, v0 + a) };
        }

        /// <summary>Gốc lưới chung trong hệ lưới (lấy từ lô đầu tiên; mọi lô cùng lưới).</summary>
        public static Pt2 OriginLocal(MultiLotResult r)
            => r.Lots.Count == 0 ? new Pt2(0, 0) : new Pt2(r.Lots[0].OriginX, r.Lots[0].OriginY);

        /// <summary>
        /// Đoạn đường lưới nằm trong ranh lô (tọa độ bản vẽ): mỗi đường lưới dọc/ngang cắt với ranh, giữ các đoạn bên trong.
        /// Dùng để vẽ lưới đã cắt theo lô.
        /// </summary>
        public static List<(Pt2 A, Pt2 B)> GridSegments(MultiLotResult r, IReadOnlyList<Pt2> boundaryWorld)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var f = new GridFrame(r.BaseX, r.BaseY, r.GridAngleDeg);
            var poly = Polygon2D.Normalize(f.ToLocal(boundaryWorld ?? throw new ArgumentNullException(nameof(boundaryWorld))));
            var o = OriginLocal(r);
            var grid = new GridDefinition(o.X, o.Y, r.CellSize, r.Columns, r.Rows);
            return ClipGridLines(poly, grid).Select(s => (f.ToWorld(s.A), f.ToWorld(s.B))).ToList();
        }

        /// <summary>Cắt các đường lưới bởi đa giác (cùng hệ tọa độ với lưới). Đoạn dài dưới 1e-9 bị bỏ.</summary>
        public static List<(Pt2 A, Pt2 B)> ClipGridLines(IReadOnlyList<Pt2> poly, GridDefinition grid)
        {
            var segs = new List<(Pt2, Pt2)>();
            if (poly == null || poly.Count < 3) return segs;
            double minX = poly.Min(p => p.X), maxX = poly.Max(p => p.X), minY = poly.Min(p => p.Y), maxY = poly.Max(p => p.Y);
            for (int i = 0; i <= grid.Columns; i++)
            {
                double x = grid.NodeX(i);
                if (x < minX - 1e-9 || x > maxX + 1e-9) continue;
                foreach (var (a, b) in Chords(poly, x, true)) segs.Add((new Pt2(x, a), new Pt2(x, b)));
            }
            for (int j = 0; j <= grid.Rows; j++)
            {
                double y = grid.NodeY(j);
                if (y < minY - 1e-9 || y > maxY + 1e-9) continue;
                foreach (var (a, b) in Chords(poly, y, false)) segs.Add((new Pt2(a, y), new Pt2(b, y)));
            }
            return segs;
        }

        /// <summary>
        /// Các đoạn của đường thẳng x = c (vertical) hoặc y = c nằm trong đa giác. Đường trùng cạnh ranh được giữ
        /// (lấy điểm giữa của mỗi khoảng để kiểm tra trong/ngoài, có xét điểm trên biên).
        /// </summary>
        private static IEnumerable<(double, double)> Chords(IReadOnlyList<Pt2> poly, double c, bool vertical)
        {
            var ts = new List<double>();
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                double a1 = vertical ? poly[j].X : poly[j].Y, b1 = vertical ? poly[j].Y : poly[j].X;
                double a2 = vertical ? poly[i].X : poly[i].Y, b2 = vertical ? poly[i].Y : poly[i].X;
                if (Math.Abs(a1 - c) < 1e-9 && Math.Abs(a2 - c) < 1e-9) { ts.Add(b1); ts.Add(b2); continue; }
                if ((a1 - c) * (a2 - c) > 0) continue;
                if (Math.Abs(a2 - a1) < 1e-15) continue;
                ts.Add(b1 + ((c - a1) * (b2 - b1) / (a2 - a1)));
            }
            ts.Sort();
            var uniq = new List<double>();
            foreach (var t in ts) if (uniq.Count == 0 || t - uniq[uniq.Count - 1] > 1e-9) uniq.Add(t);
            double? start = null, end = null;
            for (int k = 0; k + 1 < uniq.Count; k++)
            {
                double m = (uniq[k] + uniq[k + 1]) / 2;
                var p = vertical ? new Pt2(c, m) : new Pt2(m, c);
                if (!InsideOrOnBoundary(poly, p))
                {
                    if (start.HasValue) yield return (start.Value, end!.Value);
                    start = null;
                    continue;
                }
                // Nối các khoảng liền nhau (đỉnh ranh nằm trên đường lưới) thành một đoạn
                if (!start.HasValue) start = uniq[k];
                end = uniq[k + 1];
            }
            if (start.HasValue) yield return (start.Value, end!.Value);
        }

        /// <summary>Điểm trong đa giác hoặc nằm trên cạnh (sai số 1e-7).</summary>
        public static bool InsideOrOnBoundary(IReadOnlyList<Pt2> poly, Pt2 p, double tol = 1e-7)
        {
            if (Polygon2D.Contains(poly, p.X, p.Y)) return true;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                double ex = poly[i].X - poly[j].X, ey = poly[i].Y - poly[j].Y;
                double len2 = (ex * ex) + (ey * ey);
                if (len2 < 1e-24) continue;
                double t = (((p.X - poly[j].X) * ex) + ((p.Y - poly[j].Y) * ey)) / len2;
                if (t < -1e-12 || t > 1 + 1e-12) continue;
                double dx = poly[j].X + (t * ex) - p.X, dy = poly[j].Y + (t * ey) - p.Y;
                if ((dx * dx) + (dy * dy) <= tol * tol) return true;
            }
            return false;
        }

        /// <summary>Nút lưới nằm trong hoặc trên ranh lô (để đặt block cao độ nút).</summary>
        public static List<GridNode> NodesInside(GridVolumeResult lot, IReadOnlyList<Pt2> boundaryWorld)
            => lot.Nodes.Where(n => InsideOrOnBoundary(boundaryWorld, new Pt2(n.X, n.Y), 1e-6)).ToList();

        /// <summary>
        /// Điểm trên ranh lô cần ghi cao độ (block nút): giao đường lưới với ranh và đỉnh ranh, tức các đỉnh ô lẻ
        /// không trùng nút lưới. Mỗi điểm một lần, theo thứ tự ô.
        /// </summary>
        public static List<CellVertex> BoundaryPoints(GridVolumeResult lot)
        {
            static (long, long) K(double x, double y) => ((long)Math.Round(x * 1e4), (long)Math.Round(y * 1e4));
            var nodes = new HashSet<(long, long)>(lot.Nodes.Select(n => K(n.X, n.Y)));
            var seen = new HashSet<(long, long)>();
            var res = new List<CellVertex>();
            foreach (var v in lot.Cells.SelectMany(c => c.Vertices))
            {
                var k = K(v.X, v.Y);
                if (nodes.Contains(k) || !seen.Add(k)) continue;
                res.Add(v);
            }
            return res;
        }

        /// <summary>
        /// Vị trí mặc định của nhãn ranh lô: từ điểm p trên ranh đi ra NGOÀI lô một đoạn distance, theo pháp tuyến
        /// cạnh ranh gần p nhất (ranh lõm vẫn đúng phía). Không xác định được phía ngoài thì lệch chéo lên phải.
        /// </summary>
        public static Pt2 LabelOffset(Pt2 p, IReadOnlyList<Pt2> boundary, double distance)
        {
            if (boundary == null) throw new ArgumentNullException(nameof(boundary));
            int n = boundary.Count;
            double D2(int i)
            {
                var a = boundary[i];
                var b = boundary[(i + 1) % n];
                double dx = b.X - a.X, dy = b.Y - a.Y, len2 = dx * dx + dy * dy;
                if (len2 <= 1e-18) return double.MaxValue;
                double t = Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2));
                double qx = a.X + t * dx - p.X, qy = a.Y + t * dy - p.Y;
                return qx * qx + qy * qy;
            }
            double best = double.MaxValue;
            for (int i = 0; i < n; i++) best = Math.Min(best, D2(i));
            // Pháp tuyến ngoài của các cạnh gần nhất (tại đỉnh ranh: cộng 2 cạnh → phân giác góc ngoài, cả đỉnh lõm)
            double sign = Polygon2D.SignedArea(boundary) >= 0 ? 1 : -1, nx = 0, ny = 0;
            for (int i = 0; i < n && best < double.MaxValue; i++)
            {
                if (D2(i) > best + 1e-6) continue;
                var a = boundary[i];
                var b = boundary[(i + 1) % n];
                double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
                nx += sign * dy / len;
                ny += -sign * dx / len;
            }
            double nl = Math.Sqrt(nx * nx + ny * ny);
            if (nl < 1e-9) return new Pt2(p.X + distance * 0.7071, p.Y + distance * 0.7071);
            return new Pt2(p.X + nx / nl * distance, p.Y + ny / nl * distance);
        }

        // ---------------- Bảng ----------------

        private static string F(double v, int d)
            => Math.Round(v, d, MidpointRounding.AwayFromZero).ToString("F" + d.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

        /// <summary>"BẢNG TỔNG HỢP KHỐI LƯỢNG" theo lô (như mẫu của đơn vị), dòng cuối TỔNG.</summary>
        public static TableData LotSummaryTable(MultiLotResult r, int? decimals = null)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            int d = decimals ?? r.Decimals;
            // Cột bóc hữu cơ / vét bùn chỉ thêm khi có lô dùng (bảng mẫu của đơn vị giữ nguyên khi không bóc)
            bool strip = r.Lots.Any(l => l.StripVolume > 0), muck = r.Lots.Any(l => l.MuckVolume > 0);
            var head = new List<string> { "STT", "TÊN LÔ", "DIỆN TÍCH ĐẮP (M2)", "KHỐI LƯỢNG ĐẮP (M3)", "DIỆN TÍCH ĐÀO (M2)", "KHỐI LƯỢNG ĐÀO (M3)" };
            if (strip) head.Add("KL BÓC HỮU CƠ (M3)");
            if (muck) head.Add("KL VÉT BÙN (M3)");
            var t = new TableData("BẢNG TỔNG HỢP KHỐI LƯỢNG", head.ToArray());
            for (int c = 2; c < head.Count; c++) t.NumericColumns.Add(c);
            double sfa = 0, sf = 0, sca = 0, sc = 0, ss = 0, sm = 0;
            for (int k = 0; k < r.Lots.Count; k++)
            {
                var l = r.Lots[k];
                double fa = Round(l.TotalFillArea, d), fv = Round(l.TotalFill, d), ca = Round(l.TotalCutArea, d), cv = Round(l.TotalCut, d);
                double sv = Round(l.StripVolume, d), mv = Round(l.MuckVolume, d);
                sfa += fa; sf += fv; sca += ca; sc += cv; ss += sv; sm += mv;
                var row = new List<string> { (k + 1).ToString(CultureInfo.InvariantCulture), l.AreaName, F(fa, d), F(fv, d), F(ca, d), F(cv, d) };
                if (strip) row.Add(F(sv, d));
                if (muck) row.Add(F(mv, d));
                t.AddRow(row.ToArray());
            }
            var tot = new List<string> { "TỔNG", string.Empty, F(sfa, d), F(sf, d), F(sca, d), F(sc, d) };
            if (strip) tot.Add(F(ss, d));
            if (muck) tot.Add(F(sm, d));
            t.AddRow(tot.ToArray());
            t.TotalRowIndex = t.Rows.Count - 1;
            t.Merges.Add(new TableMerge(t.TotalRowIndex, 0, 1, 2));
            return t;
        }

        /// <summary>
        /// "BẢNG KHỐI LƯỢNG" theo cột lưới (Cột k = cột C&lt;k&gt; của tên ô), cộng mọi lô; cột cuối TỔNG.
        /// Chỉ lấy các cột có ô trong ranh.
        /// </summary>
        public static TableData ColumnTable(MultiLotResult r, int? decimals = null)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            int d = decimals ?? r.Decimals;
            var cells = r.Lots.SelectMany(l => l.Cells).Where(c => c.Status != CellStatus.ThieuCaoDo).ToList();
            var cols = cells.Select(c => c.I).Distinct().OrderBy(i => i).ToList();
            var headers = new List<string> { string.Empty };
            headers.AddRange(cols.Select(i => "Cột " + (i + 1).ToString(CultureInfo.InvariantCulture)));
            headers.Add("TỔNG");
            var t = new TableData("BẢNG KHỐI LƯỢNG", headers);
            for (int c = 1; c < headers.Count; c++) t.NumericColumns.Add(c);
            var rows = new (string Label, Func<GridCell, double> Get)[]
            {
                ("DIỆN TÍCH ĐẮP (M2)", c => c.FillArea),
                ("KHỐI LƯỢNG ĐẮP (M3)", c => c.Fill),
                ("DIỆN TÍCH ĐÀO (M2)", c => c.CutArea),
                ("KHỐI LƯỢNG ĐÀO (M3)", c => c.Cut),
            };
            foreach (var row in rows)
            {
                var vals = new List<string> { row.Label };
                double total = 0;
                foreach (int i in cols)
                {
                    double v = Round(cells.Where(c => c.I == i).Sum(row.Get), d);
                    total += v;
                    vals.Add(F(v, d));
                }
                vals.Add(F(total, d));
                t.AddRow(vals.ToArray());
            }
            return t;
        }

        /// <summary>
        /// Ô có đỉnh CDTN hoặc CDTK bằng 0 (|z| &lt; 0,5 mm) trong khi trung vị cao độ của lô &gt; 1 m: gần như chắc chắn là dữ liệu mặt lỗi.
        /// </summary>
        public static List<string> ZeroElevationCells(GridVolumeResult r)
        {
            var list = new List<string>();
            if (r == null) return list;
            List<double> All(Func<CellVertex, double?> f) => r.Cells.SelectMany(c => c.Vertices).Select(f).Where(z => z.HasValue).Select(z => z!.Value).OrderBy(z => z).ToList();
            double Median(List<double> v) => v.Count == 0 ? 0 : v[v.Count / 2];
            bool exHigh = Median(All(v => v.ExistingZ)) > 1, deHigh = Median(All(v => v.DesignZ)) > 1;
            if (!exHigh && !deHigh) return list;
            foreach (var c in r.Cells)
                if (c.Vertices.Any(v => (exHigh && v.ExistingZ.HasValue && Math.Abs(v.ExistingZ.Value) < 0.0005)
                                     || (deHigh && v.DesignZ.HasValue && Math.Abs(v.DesignZ.Value) < 0.0005)))
                    list.Add(c.Name);
            return list;
        }

        private static double Round(double v, int d) => Math.Round(v, d, MidpointRounding.AwayFromZero);

        /// <summary>
        /// Bảng so sánh với Volume Surface của Civil 3D (chỉ các lô có kiểm tra chéo); null nếu không có lô nào.
        /// Chênh % = (tool − Civil 3D) / Civil 3D.
        /// </summary>
        public static TableData? CrossCheckTable(MultiLotResult r, int? decimals = null)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var lots = r.Lots.Where(l => l.CheckFill.HasValue && l.CheckCut.HasValue).ToList();
            if (lots.Count == 0) return null;
            int d = decimals ?? r.Decimals;
            var t = new TableData("KIỂM TRA CHÉO VỚI VOLUME SURFACE CIVIL 3D", new[]
            {
                "TÊN LÔ", "ĐẮP TOOL (M3)", "ĐẮP C3D (M3)", "CHÊNH ĐẮP (%)", "ĐÀO TOOL (M3)", "ĐÀO C3D (M3)", "CHÊNH ĐÀO (%)",
            });
            for (int c = 1; c <= 6; c++) t.NumericColumns.Add(c);
            foreach (var l in lots)
                t.AddRow(l.AreaName, F(l.TotalFill, d), F(l.CheckFill!.Value, d), Pct(l.TotalFill, l.CheckFill.Value),
                         F(l.TotalCut, d), F(l.CheckCut!.Value, d), Pct(l.TotalCut, l.CheckCut.Value));
            return t;
        }

        /// <summary>(a − b) / b theo %, 2 chữ số; b ≈ 0 → "-".</summary>
        public static string Pct(double tool, double reference)
            => Math.Abs(reference) < 1e-9 ? "-" : ((tool - reference) / reference * 100).ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>
        /// Sổ Excel nhiều lô: sheet "TONG HOP" (theo lô), "THEO COT" (theo cột lưới), rồi mỗi lô một sheet
        /// "BẢNG THỐNG KÊ CHI TIẾT" theo mẫu. Cột/hàng TỔNG dùng công thức SUM.
        /// </summary>
        public static XlsxWorkbook ToWorkbook(MultiLotResult r, int? decimals = null)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            int d = decimals ?? r.Decimals;
            var wb = new XlsxWorkbook();
            WriteTableSheet(wb.AddSheet("TONG HOP"), LotSummaryTable(r, d), d, sumColumnTotals: true);
            WriteTableSheet(wb.AddSheet("THEO COT"), ColumnTable(r, d), d, sumColumnTotals: false);
            var cc = CrossCheckTable(r, d);
            if (cc != null) WriteTableSheet(wb.AddSheet("KIEM TRA C3D"), cc, d, sumColumnTotals: false, rowTotalColumn: false);
            foreach (var l in r.Lots) GridVolumeCalculator.AddDetailSheet(wb, l, l.AreaName, d);
            return wb;
        }

        /// <summary>Ghi một TableData vào sheet: tiêu đề gộp, hàng tiêu đề, số dạng số, tổng bằng công thức SUM.</summary>
        public static void WriteTableSheet(XlsxSheet sh, TableData t, int decimals, bool sumColumnTotals, bool rowTotalColumn = true)
        {
            string fmt = GridVolumeCalculator.NumberFormat(decimals);
            var thin = XlsxStyle.Default.WithAlign(XlsxHAlign.Center, true).WithBorder(XlsxBorderStyle.Thin);
            var head = thin.WithFont(11, true);
            var num = thin.WithFormat(fmt);
            int last = t.ColumnCount - 1;
            sh.Landscape = true;
            sh.FitToWidth = true;
            sh.Merge(0, 0, 0, last, t.Title, XlsxStyle.Default.WithFont(16, true).WithAlign(XlsxHAlign.Center));
            sh.RowHeights[0] = 26;
            for (int c = 0; c <= last; c++) sh.SetCell(1, c, t.Headers[c], head);
            sh.RowHeights[1] = 32;
            sh.FreezeRows = 2;
            int first = 2;
            for (int rr = 0; rr < t.Rows.Count; rr++)
            {
                int row = first + rr;
                bool isTotal = rr == t.TotalRowIndex;
                for (int c = 0; c <= last; c++)
                {
                    string s = t.Rows[rr][c];
                    bool numeric = t.NumericColumns.Contains(c) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
                    var st = isTotal ? (numeric ? num.WithBold() : head) : (numeric ? num : thin);
                    if (isTotal && sumColumnTotals && numeric && t.Rows.Count > 1)
                    {
                        string col = XlsxWorkbook.ColumnName(c);
                        sh.SetFormula(row, c, "=SUM(" + col + (first + 1).ToString(CultureInfo.InvariantCulture) + ":" + col + row.ToString(CultureInfo.InvariantCulture) + ")",
                                      double.Parse(s, CultureInfo.InvariantCulture), st);
                    }
                    else if (!sumColumnTotals && rowTotalColumn && numeric && c == last && last >= 2)
                    {
                        // Cột TỔNG theo hàng (bảng theo cột lưới)
                        string r1 = XlsxWorkbook.ColumnName(1) + (row + 1).ToString(CultureInfo.InvariantCulture);
                        string r2 = XlsxWorkbook.ColumnName(last - 1) + (row + 1).ToString(CultureInfo.InvariantCulture);
                        sh.SetFormula(row, c, "=SUM(" + r1 + ":" + r2 + ")", double.Parse(s, CultureInfo.InvariantCulture), st.WithBold());
                    }
                    else
                    {
                        sh.SetCell(row, c, numeric ? (object)double.Parse(s, CultureInfo.InvariantCulture) : s, st);
                    }
                }
            }
            foreach (var m in t.Merges)
            {
                int r1 = first + m.Row, c1 = m.Col;
                sh.Merge(r1, c1, r1 + m.RowSpan - 1, c1 + m.ColSpan - 1, t.Rows[m.Row][m.Col], t.TotalRowIndex == m.Row ? head : thin);
            }
            for (int c = 0; c <= last; c++) sh.ColumnWidths[c] = c == 0 ? (sumColumnTotals ? 8 : 24) : 14;
        }
    }
}
