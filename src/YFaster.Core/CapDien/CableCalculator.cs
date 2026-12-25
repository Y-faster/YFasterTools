using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YFaster.Core.Export;
using YFaster.Core.Geometry;

namespace YFaster.Core.CapDien
{
    /// <summary>
    /// Chiều dài cáp: Lc = m·[L·(1 + k/100) + Σ nᵢ·aᵢ]. m số sợi, L chiều dài đường vẽ, k % dự phòng, a chiều dài lên hoặc xuống tại
    /// cột/tủ; n = 1 ở đầu cáp, n = 2 ở cột trung gian (cáp vào rồi ra).
    /// </summary>
    public static class CableCalculator
    {
        /// <summary>Hai đường lệch nhau không quá giá trị này (m) trên suốt chiều dài coi là chồng khít.</summary>
        public const double DuplicateTolerance = 0.01;

        /// <summary>Tên các mức dự phòng đang để 0, để hỏi người dùng trước khi tính.</summary>
        public static List<string> ZeroAllowances(CableInput o, bool hasPoles, bool hasCabinets)
        {
            var list = new List<string>();
            if (o.AllowancePercent == 0) list.Add("dự phòng theo chiều dài (k)");
            if (hasPoles && o.DropAtPole == 0) list.Add("chiều dài lên, xuống cột (a)");
            if (hasCabinets && o.DropAtCabinet == 0) list.Add("chiều dài vào, ra tủ (a)");
            return list;
        }

        public static void Validate(CableInput o)
        {
            if (o == null) throw new ArgumentNullException(nameof(o));
            if (!(o.AllowancePercent >= 0 && o.AllowancePercent <= 100)) throw new ArgumentException("Dự phòng theo chiều dài phải từ 0 đến 100 %.");
            if (!(o.DropAtPole >= 0) || !(o.DropAtCabinet >= 0)) throw new ArgumentException("Chiều dài lên, xuống cột và tủ không được âm.");
            if (!(o.Tolerance > 0)) throw new ArgumentException("Dung sai nối cáp phải lớn hơn 0.");
        }

        /// <summary>Loại cáp có hiệu lực của một đường: gán riêng trước, rồi tới layer. Null = chưa gán.</summary>
        public static CableSpec? EffectiveSpec(CablePath p, IEnumerable<CableLayerSpec>? layers)
        {
            if (p.Spec != null && !p.Spec.IsEmpty) return p.Spec;
            var l = (layers ?? Enumerable.Empty<CableLayerSpec>()).LastOrDefault(x => x?.Spec != null && string.Equals(x.Layer?.Trim(), p.Layer, StringComparison.OrdinalIgnoreCase));
            return l == null || l.Spec.IsEmpty ? null : l.Spec;
        }

        /// <param name="paths">Các đường cần xét. Đường chưa gán loại vào danh sách không cộng.</param>
        /// <param name="trenches">Các đường trên layer hào.</param>
        public static CableResult Build(IEnumerable<CablePath> paths, IReadOnlyList<CableNode> nodes, IEnumerable<CablePath> trenches, CableInput o)
        {
            if (paths == null) throw new ArgumentNullException(nameof(paths));
            Validate(o);
            nodes ??= new CableNode[0];
            var res = new CableResult { AllowancePercent = o.AllowancePercent, DropAtPole = o.DropAtPole, DropAtCabinet = o.DropAtCabinet };
            var done = new List<(CablePath Path, CableSpec Spec)>();
            bool touchedPole = false, touchedCabinet = false;
            int crossSpec = 0, crowded = 0;

            foreach (var p in paths)
            {
                if (p.Points.Count < 2 || !(p.Length > 0)) { res.Excluded.Add(Issue(p, "Đường có chiều dài bằng 0")); continue; }
                var spec = EffectiveSpec(p, o.Layers);
                if (spec == null) { res.Excluded.Add(Issue(p, "Chưa gán loại cáp")); continue; }
                if (spec.Strands < 1) { res.Excluded.Add(Issue(p, "Số sợi phải từ 1")); continue; }
                bool dup = false, other = false;
                foreach (var d in done)
                {
                    if (!Coincident(p, d.Path)) continue;
                    if (spec.Same(d.Spec)) { res.Excluded.Add(Issue(p, "Chồng khít với đường " + d.Path.Handle)); dup = true; break; }
                    other = true;
                }
                if (dup) continue;
                if (other) crossSpec++;
                done.Add((p, spec));

                var row = new CableRow { Handle = p.Handle, Layer = p.Layer, Spec = spec, Length = p.Length };
                (row.MidX, row.MidY) = Mid(p);
                Connect(p, nodes, o, row, ref touchedPole, ref touchedCabinet, ref crowded);
                row.Total = spec.Strands * ((p.Length * (1 + (o.AllowancePercent / 100))) + row.Drop);
                var open = new List<string>();
                if (IsClosed(p) && row.StartNode.Length == 0)
                {
                    open.Add("đường khép kín"); // không có đầu cáp
                }
                else
                {
                    if (row.StartNode.Length == 0) open.Add("hở đầu");
                    if (row.EndNode.Length == 0) open.Add("hở cuối");
                    res.OpenEnds += open.Count;
                }
                row.Note = string.Join(", ", open);
                res.Cables.Add(row);
            }

            res.TotalLength = res.Cables.Sum(c => c.Total);
            res.CableSummary = res.Cables.GroupBy(c => Key(c.Spec.CableType) + "|" + Key(c.Spec.Section))
                .Select(g => new CableSum { Name = g.First().Spec.CableType.Trim(), Section = g.First().Spec.Section.Trim(), Count = g.Count(), Length = g.Sum(c => c.Length), Total = g.Sum(c => c.Total) })
                .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.Section, ThoatNuoc.NaturalComparer.Instance).ToList();
            res.ConduitSummary = res.Cables.Where(c => !string.IsNullOrWhiteSpace(c.Spec.Conduit)).GroupBy(c => Key(c.Spec.Conduit))
                .Select(g => new CableSum { Name = g.First().Spec.Conduit.Trim(), Count = g.Count(), Length = g.Sum(c => c.Length), Total = g.Sum(c => c.Length) })
                .OrderBy(s => s.Name, ThoatNuoc.NaturalComparer.Instance).ToList();

            var seen = new List<CablePath>();
            foreach (var t in (trenches ?? Enumerable.Empty<CablePath>()).Where(t => t.Points.Count > 1 && t.Length > 0))
            {
                if (seen.Any(x => Coincident(t, x))) { res.Excluded.Add(Issue(t, "Hào chồng khít")); continue; }
                seen.Add(t);
            }
            res.TrenchSummary = seen.GroupBy(t => Key(t.Layer)).Select(g => new CableSum { Name = g.First().Layer, Count = g.Count(), Length = g.Sum(t => t.Length), Total = g.Sum(t => t.Length) })
                .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            res.TotalTrench = res.TrenchSummary.Sum(s => s.Length);

            if (res.Cables.Count > 0)
            {
                var zero = ZeroAllowances(o, touchedPole, touchedCabinet);
                if (zero.Count > 0) res.Warnings.Add("Chưa tính dự phòng: " + string.Join(", ", zero) + " đang để 0.");
            }
            if (res.OpenEnds > 0) res.Warnings.Add(res.OpenEnds + " đầu cáp hở (cách cột, tủ quá " + N(o.Tolerance) + " m hoặc cột, tủ chưa khai báo): không cộng chiều dài lên, xuống tại đó.");
            if (res.Excluded.Count > 0) res.Warnings.Add(res.Excluded.Count + " đường không cộng vào tổng (chồng khít, chưa gán loại hoặc sai dữ liệu), xem danh sách riêng.");
            if (crossSpec > 0) res.Notes.Add(crossSpec + " đường chồng khít với cáp khác loại: vẫn cộng, vì có thể là nhiều loại cáp đi chung tuyến.");
            if (crowded > 0) res.Notes.Add(crowded + " chỗ có nhiều cột, tủ chèn trùng nhau hoặc cùng nằm trong dung sai của một đầu cáp: chỉ tính một cột, tủ gần nhất (bằng nhau thì lấy tủ).");
            if (res.ConduitSummary.Count > 0) res.Notes.Add("Ống luồn tính theo chiều dài đường vẽ, không nhân số sợi, chưa có dự phòng.");
            return res;
        }

        /// <summary>Hai cột, tủ cách nhau không quá mức này (m) coi là chèn trùng chỗ.</summary>
        private const double SameNode = 0.1;

        private static void Connect(CablePath p, IReadOnlyList<CableNode> nodes, CableInput o, CableRow row, ref bool touchedPole, ref bool touchedCabinet, ref int crowded)
        {
            double tol = o.Tolerance;
            double x0 = p.Points.Min(q => q.X) - tol, x1 = p.Points.Max(q => q.X) + tol, y0 = p.Points.Min(q => q.Y) - tol, y1 = p.Points.Max(q => q.Y) + tol;
            var near = nodes.Where(n => n.X >= x0 && n.X <= x1 && n.Y >= y0 && n.Y <= y1).ToList();
            CableNode? start = Nearest(near, p.Points[0], tol, ref crowded), end = Nearest(near, p.Points[p.Points.Count - 1], tol, ref crowded);
            double Drop(CableNode n) => n.Kind == CdKind.Tu ? o.DropAtCabinet : o.DropAtPole;

            if (start != null) { row.StartNode = Label(start); row.Drop += Drop(start); Touch(start, ref touchedPole, ref touchedCabinet); }
            if (end != null) { row.EndNode = Label(end); row.Drop += Drop(end); Touch(end, ref touchedPole, ref touchedCabinet); }
            // Mỗi lần đường đi vào vòng tròn dung sai rồi ra là một lần qua cột; lần chạm hai đầu đã tính ở trên.
            // Hai block chèn trùng chỗ chỉ tính một. Tủ đặt cạnh cột là hai thiết bị thật, vẫn tính đủ.
            var used = new List<(CableNode Node, double From, double To)>();
            foreach (var x in near.SelectMany(n => Passes(p.Points, new Pt2(n.X, n.Y), tol).Where(v => !v.Start && !v.End).Select(v => (Node: n, Pass: v)))
                                  .OrderBy(x => Math.Round(Distance(new Pt2(x.Node.X, x.Node.Y), p.Points), 3)).ThenBy(x => x.Node.Kind == CdKind.Tu ? 0 : 1).ToList())
            {
                if (used.Any(u => x.Pass.From < u.To && u.From < x.Pass.To && Dist(new Pt2(u.Node.X, u.Node.Y), new Pt2(x.Node.X, x.Node.Y)) <= SameNode)) { crowded++; continue; }
                used.Add((x.Node, x.Pass.From, x.Pass.To));
                row.PassCount++;
                row.Drop += 2 * Drop(x.Node);
                Touch(x.Node, ref touchedPole, ref touchedCabinet);
            }
        }

        private static void Touch(CableNode n, ref bool pole, ref bool cabinet)
        {
            if (n.Kind == CdKind.Tu) cabinet = true; else pole = true;
        }

        private static string Label(CableNode n) => string.IsNullOrWhiteSpace(n.Name) ? (n.Kind == CdKind.Tu ? "Tủ" : "Cột") : n.Name;

        private static CableNode? Nearest(List<CableNode> nodes, Pt2 p, double tol, ref int crowded)
        {
            var hit = nodes.Select(n => (Node: n, D: Dist(new Pt2(n.X, n.Y), p))).Where(x => x.D <= tol).OrderBy(x => Math.Round(x.D, 3)).ThenBy(x => x.Node.Kind == CdKind.Tu ? 0 : 1).ToList();
            if (hit.Count > 1) crowded++;
            return hit.Count > 0 ? hit[0].Node : null;
        }

        /// <summary>Các quãng liên tục của đường nằm trong vòng tròn tâm <paramref name="c"/> bán kính <paramref name="r"/>.</summary>
        internal static List<(bool Start, bool End, double From, double To)> Passes(IReadOnlyList<Pt2> pts, Pt2 c, double r)
        {
            var list = new List<(bool, bool, double, double)>();
            bool inside = false, fromStart = false, first = true;
            double at = 0, from = 0;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                double dx = pts[i + 1].X - pts[i].X, dy = pts[i + 1].Y - pts[i].Y, fx = pts[i].X - c.X, fy = pts[i].Y - c.Y;
                double a = (dx * dx) + (dy * dy);
                if (a < 1e-18) continue;
                double seg = Math.Sqrt(a), begin = at;
                bool isFirst = first; // đoạn khác 0 đầu tiên: đỉnh đầu có thể bị vẽ trùng
                first = false;
                at += seg;
                double b = 2 * ((fx * dx) + (fy * dy)), q = (fx * fx) + (fy * fy) - (r * r), disc = (b * b) - (4 * a * q);
                double t0 = 2, t1 = -1;
                if (disc >= 0)
                {
                    double root = Math.Sqrt(disc);
                    t0 = Math.Max(0, (-b - root) / (2 * a));
                    t1 = Math.Min(1, (-b + root) / (2 * a));
                }
                bool hit = t0 <= t1;
                if (inside && (!hit || t0 > 1e-9)) { list.Add((fromStart, false, from, begin)); inside = false; }
                if (!hit) continue;
                if (!inside) { inside = true; from = begin + (t0 * seg); fromStart = isFirst && t0 <= 1e-9; }
                if (t1 < 1 - 1e-9) { list.Add((fromStart, false, from, begin + (t1 * seg))); inside = false; }
            }
            if (inside) list.Add((fromStart, true, from, at));
            return list;
        }

        /// <summary>Hai đường trùng nhau trên suốt chiều dài (cùng hoặc ngược chiều vẽ).</summary>
        internal static bool Coincident(CablePath a, CablePath b)
        {
            const double tol = DuplicateTolerance;
            if (Math.Abs(a.Length - b.Length) > tol) return false;
            Pt2 a0 = a.Points[0], a1 = a.Points[a.Points.Count - 1], b0 = b.Points[0], b1 = b.Points[b.Points.Count - 1];
            bool loops = IsClosed(a) && IsClosed(b); // đường kín: đỉnh đầu có thể khác nhau
            if (!loops && !((Dist(a0, b0) <= tol && Dist(a1, b1) <= tol) || (Dist(a0, b1) <= tol && Dist(a1, b0) <= tol))) return false;
            return a.Points.All(p => Distance(p, b.Points) <= tol) && b.Points.All(p => Distance(p, a.Points) <= tol);
        }

        private static bool IsClosed(CablePath p) => p.Points.Count > 2 && Dist(p.Points[0], p.Points[p.Points.Count - 1]) <= DuplicateTolerance;

        private static double Distance(Pt2 p, IReadOnlyList<Pt2> line)
        {
            double best = double.MaxValue;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                double dx = line[i + 1].X - line[i].X, dy = line[i + 1].Y - line[i].Y, l2 = (dx * dx) + (dy * dy);
                double t = l2 < 1e-18 ? 0 : Math.Max(0, Math.Min(1, (((p.X - line[i].X) * dx) + ((p.Y - line[i].Y) * dy)) / l2));
                best = Math.Min(best, Dist(p, new Pt2(line[i].X + (t * dx), line[i].Y + (t * dy))));
            }
            return best;
        }

        private static (double, double) Mid(CablePath p)
        {
            if (p.Points.Count == 0) return (0, 0);
            double total = 0;
            for (int i = 0; i + 1 < p.Points.Count; i++) total += Dist(p.Points[i], p.Points[i + 1]);
            double left = total / 2;
            for (int i = 0; i + 1 < p.Points.Count; i++)
            {
                double d = Dist(p.Points[i], p.Points[i + 1]);
                if (d >= left && d > 0) return (p.Points[i].X + ((p.Points[i + 1].X - p.Points[i].X) * left / d), p.Points[i].Y + ((p.Points[i + 1].Y - p.Points[i].Y) * left / d));
                left -= d;
            }
            return (p.Points[0].X, p.Points[0].Y);
        }

        private static CableIssue Issue(CablePath p, string reason)
        {
            var i = new CableIssue { Handle = p.Handle, Layer = p.Layer, Length = p.Length, Reason = reason };
            (i.MidX, i.MidY) = Mid(p);
            return i;
        }

        private static string Key(string? s) => (s ?? string.Empty).Trim().ToUpperInvariant();

        private static double Dist(Pt2 a, Pt2 b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

        private static string N(double v) => v.ToString("0.###", CultureInfo.CurrentCulture);

        // ---------- bảng ----------

        public static readonly string[] Headers =
            { "Loại cáp", "Tiết diện", "Số sợi", "Ống luồn", "Từ", "Đến", "Qua cột", "Dài đường vẽ (m)", "Lên, xuống (m)", "Dài cáp (m)", "Layer", "Ghi chú" };
        public static readonly string[] SummaryHeaders = { "Hạng mục", "Loại", "Tiết diện", "Đơn vị", "Khối lượng" };
        public static readonly string[] ExcludedHeaders = { "Lý do", "Layer", "Chiều dài (m)", "Handle" };

        /// <summary>Dòng ghi cách tính, đặt dưới tiêu đề bảng.</summary>
        public static string FormulaNote(CableResult r)
            => "Dài cáp = số sợi × [dài đường vẽ × (1 + " + N(r.AllowancePercent) + " %) + lên, xuống]; mỗi lần lên hoặc xuống: cột " + N(r.DropAtPole)
               + " m, tủ " + N(r.DropAtCabinet) + " m.";

        public static List<object?[]> SummaryRows(CableResult r)
        {
            var rows = new List<object?[]>();
            foreach (var s in r.CableSummary) rows.Add(new object?[] { "Cáp điện", s.Name, s.Section, "m", Math.Round(s.Total, 1) });
            rows.Add(new object?[] { "Tổng chiều dài cáp", null, null, "m", Math.Round(r.TotalLength, 1) });
            foreach (var s in r.ConduitSummary) rows.Add(new object?[] { "Ống luồn", s.Name, null, "m", Math.Round(s.Length, 1) });
            foreach (var s in r.TrenchSummary) rows.Add(new object?[] { "Hào cáp", s.Name, null, "m", Math.Round(s.Length, 1) });
            return rows;
        }

        public static void AddSheets(XlsxWorkbook wb, CableResult r)
        {
            var s = wb.AddSheet("CÁP");
            s.TitleLines.Add("BẢNG THỐNG KÊ CÁP ĐIỆN");
            s.TitleLines.Add(FormulaNote(r));
            s.Headers.Add("STT");
            s.Headers.AddRange(Headers);
            int n = 1;
            foreach (var c in r.Cables)
                s.AddRow(n++, c.Spec.CableType, c.Spec.Section, c.Spec.Strands, c.Spec.Conduit, c.StartNode, c.EndNode, c.PassCount,
                         Math.Round(c.Length, 2), Math.Round(c.Drop, 2), Math.Round(c.Total, 2), c.Layer, c.Note);
            s.AddRow(null, "TỔNG", null, null, null, null, null, null, null, null, Math.Round(r.TotalLength, 2)).Bold = true;
            for (int k = 8; k <= 10; k++) s.ColumnFormats[k] = "#,##0.00";
            PoleTable.Page(s);

            s = wb.AddSheet("TỔNG HỢP CÁP");
            s.TitleLines.Add("TỔNG HỢP CÁP, ỐNG LUỒN, HÀO CÁP");
            s.Headers.AddRange(SummaryHeaders);
            foreach (var row in SummaryRows(r)) s.AddRow(row);
            foreach (string w in r.Warnings.Concat(r.Notes)) s.AddRow("Ghi chú: " + w);
            s.ColumnFormats[4] = "#,##0.0";
            PoleTable.Page(s);

            if (r.Excluded.Count == 0) return;
            s = wb.AddSheet("CÁP KHÔNG CỘNG");
            s.TitleLines.Add("CÁC ĐƯỜNG KHÔNG CỘNG VÀO TỔNG");
            s.Headers.AddRange(ExcludedHeaders);
            foreach (var x in r.Excluded) s.AddRow(x.Reason, x.Layer, Math.Round(x.Length, 2), x.Handle);
            s.ColumnFormats[2] = "#,##0.00";
            PoleTable.Page(s);
        }

        public static XlsxWorkbook ToWorkbook(CableResult r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var wb = new XlsxWorkbook();
            AddSheets(wb, r);
            return wb;
        }
    }
}
