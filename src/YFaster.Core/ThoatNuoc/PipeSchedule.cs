using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using YFaster.Core.Export;

namespace YFaster.Core.ThoatNuoc
{
    [Description("Tham số hào đặt cống (ước tính khối lượng). Mọi giá trị do người dùng nhập theo biện pháp thi công; 0 = bỏ qua.")]
    public sealed class TrenchOptions
    {
        [Description("Tính khối lượng hào.")] public bool Compute { get; set; } = true;
        [Description("Mở rộng đáy hào mỗi bên so với đường kính ngoài (m).")] public double ExtraWidthEachSide { get; set; }
        [Description("Chiều dày lớp đệm dưới đáy ống (m).")] public double BeddingThickness { get; set; }
        [Description("Hệ số mái hào m (ngang/đứng); 0 = vách đứng.")] public double SideSlope { get; set; }
    }

    [Description("Tham số lệnh YT_TN_THONGKE: thống kê cống, giếng và khối lượng đào hào.")]
    public sealed class PipeScheduleInput
    {
        [Description("Tên mạng cống; rỗng = mọi mạng.")] public List<string> NetworkNames { get; set; } = new List<string>();
        [Description("Mặt đất để tính độ sâu đào; rỗng = cao độ nắp giếng hai đầu.")] public string? GroundSurfaceName { get; set; }
        [Description("Khoảng cách lấy mẫu cao độ đất dọc cống (m).")] public double SampleStep { get; set; } = 5;
        public TrenchOptions Trench { get; set; } = new TrenchOptions();
        [Description("Đường dẫn .xlsx để ghi; rỗng = không ghi.")] public string? ExcelPath { get; set; }
    }

    [Description("Một dòng bảng thống kê cống.")]
    public sealed class PipeScheduleRow
    {
        public string Network { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Handle { get; set; } = string.Empty;
        [Description("Giếng thượng lưu.")] public string From { get; set; } = string.Empty;
        [Description("Giếng hạ lưu.")] public string To { get; set; } = string.Empty;
        public string SizeName { get; set; } = string.Empty;
        public string Material { get; set; } = string.Empty;
        public int DiameterMm { get; set; }
        [Description("Chiều dài bằng thân cống (m).")] public double Length { get; set; }
        [Description("Độ dốc theo chiều chảy (‰).")] public double SlopePermille { get; set; }
        public double InvertUp { get; set; }
        public double InvertDown { get; set; }
        public double? GroundUp { get; set; }
        public double? GroundDown { get; set; }
        [Description("Độ sâu đào (đất − đáy hào) đầu thượng lưu (m).")] public double? DepthUp { get; set; }
        public double? DepthDown { get; set; }
        [Description("Bề rộng đáy hào (m).")] public double TrenchWidth { get; set; }
        [Description("Khối lượng đào hào (m³); null = thiếu cao độ đất.")] public double? CutVolume { get; set; }
        public double BeddingVolume { get; set; }
        [Description("Thể tích ống chiếm chỗ (m³).")] public double PipeVolume { get; set; }
        public double? BackfillVolume { get; set; }
        [Description("Độ sâu chôn nhỏ nhất dọc cống, tới đỉnh ngoài ống (m): tính trên Reference Surface của cống nếu có, không thì trên mặt đất của lần chạy.")] public double? MinCover { get; set; }
        [Description("true = MinCover tính trên Reference Surface của cống (so trực tiếp được với C3dMinCover).")] public bool MinCoverOnRefSurface { get; set; }
        [Description("Minimum Cover do Civil 3D tính theo Reference Surface của cống (m).")] public double? C3dMinCover { get; set; }
        [Description("Reference Surface của cống trong Civil 3D.")] public string C3dReferenceSurface { get; set; } = string.Empty;
    }

    [Description("Một dòng bảng thống kê giếng.")]
    public sealed class StructureScheduleRow
    {
        public string Network { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Handle { get; set; } = string.Empty;
        public string SizeName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public double? Rim { get; set; }
        public double? Sump { get; set; }
        [Description("Chiều sâu = nắp − đáy (m).")] public double? Depth { get; set; }
        public int PipeCount { get; set; }
    }

    [Description("Tổng hợp chiều dài cống theo cỡ và vật liệu.")]
    public sealed class PipeSummaryRow
    {
        public string SizeName { get; set; } = string.Empty;
        public string Material { get; set; } = string.Empty;
        public int DiameterMm { get; set; }
        public int Count { get; set; }
        public double Length { get; set; }
    }

    [Description("Tổng hợp số giếng theo loại.")]
    public sealed class StructureSummaryRow
    {
        public string SizeName { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    [Description("Kết quả lệnh YT_TN_THONGKE.")]
    public sealed class PipeScheduleResult
    {
        public List<PipeScheduleRow> Pipes { get; set; } = new List<PipeScheduleRow>();
        public List<StructureScheduleRow> Structures { get; set; } = new List<StructureScheduleRow>();
        public List<PipeSummaryRow> PipeSummary { get; set; } = new List<PipeSummaryRow>();
        public List<StructureSummaryRow> StructureSummary { get; set; } = new List<StructureSummaryRow>();
        public double TotalLength { get; set; }
        public double TotalCut { get; set; }
        public double TotalBedding { get; set; }
        public double TotalPipeVolume { get; set; }
        public double TotalBackfill { get; set; }
        public TrenchOptions Trench { get; set; } = new TrenchOptions();
        public List<string> Notes { get; set; } = new List<string>();
        public string ExcelPath { get; set; } = string.Empty;
    }

    /// <summary>Logic thống kê cống/giếng và khối lượng hào (YT_TN_THONGKE), không cần Civil 3D.</summary>
    public static class PipeSchedule
    {
        public static PipeScheduleResult Build(IEnumerable<TnPipe> pipes, IEnumerable<TnStructure> structures, TrenchOptions? trench)
        {
            if (pipes == null) throw new ArgumentNullException(nameof(pipes));
            if (structures == null) throw new ArgumentNullException(nameof(structures));
            trench ??= new TrenchOptions();
            if (trench.ExtraWidthEachSide < 0 || trench.BeddingThickness < 0 || trench.SideSlope < 0)
                throw new ArgumentException("Tham số hào (mở rộng, đệm, hệ số mái) không được âm.");

            var pl = pipes.Where(p => p != null).ToList();
            var sl = structures.Where(s => s != null).ToList();
            var res = new PipeScheduleResult { Trench = trench };
            int missingGround = 0, negativeDepth = 0;

            foreach (var net in pl.GroupBy(p => p.Network ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                var map = TnPipeMath.StructureMap(sl.Where(s => string.Equals(s.Network ?? string.Empty, net.Key, StringComparison.OrdinalIgnoreCase)));
                foreach (var p in net)
                {
                    var row = Row(p, map, trench, out bool missing, out bool negative);
                    if (missing) missingGround++;
                    if (negative) negativeDepth++;
                    res.Pipes.Add(row);
                }
            }

            foreach (var s in sl)
            {
                int n = pl.Count(p => string.Equals(p.Network, s.Network, StringComparison.OrdinalIgnoreCase)
                                      && (TnPipeMath.Same(p.StartStructure, s.Name) || TnPipeMath.Same(p.EndStructure, s.Name)));
                res.Structures.Add(new StructureScheduleRow
                {
                    Network = s.Network, Name = s.Name, Handle = s.Handle, SizeName = s.SizeName, Description = s.Description,
                    X = s.X, Y = s.Y, Rim = s.RimElevation, Sump = s.SumpElevation,
                    Depth = s.RimElevation.HasValue && s.SumpElevation.HasValue ? s.RimElevation - s.SumpElevation : null,
                    PipeCount = n,
                });
            }

            var cmp = StringComparer.CurrentCultureIgnoreCase;
            res.Pipes = res.Pipes.OrderBy(r => r.Network, cmp).ThenBy(r => r.Name, NaturalComparer.Instance).ToList();
            res.Structures = res.Structures.OrderBy(r => r.Network, cmp).ThenBy(r => r.Name, NaturalComparer.Instance).ToList();
            res.PipeSummary = res.Pipes
                .GroupBy(r => (r.SizeName ?? string.Empty) + "\u0001" + (r.Material ?? string.Empty), StringComparer.OrdinalIgnoreCase)
                .Select(g => new PipeSummaryRow
                {
                    SizeName = g.First().SizeName, Material = g.First().Material, DiameterMm = g.First().DiameterMm,
                    Count = g.Count(), Length = g.Sum(r => r.Length),
                })
                .OrderBy(r => r.DiameterMm).ThenBy(r => r.SizeName, cmp).ToList();
            res.StructureSummary = res.Structures
                .GroupBy(r => r.SizeName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .Select(g => new StructureSummaryRow { SizeName = g.First().SizeName, Count = g.Count() })
                .OrderBy(r => r.SizeName, cmp).ToList();

            res.TotalLength = res.Pipes.Sum(r => r.Length);
            if (trench.Compute)
            {
                res.TotalCut = res.Pipes.Sum(r => r.CutVolume ?? 0);
                res.TotalBedding = res.Pipes.Sum(r => r.BeddingVolume);
                res.TotalPipeVolume = res.Pipes.Sum(r => r.PipeVolume);
                res.TotalBackfill = res.Pipes.Sum(r => r.BackfillVolume ?? 0);
                if (missingGround > 0)
                    res.Notes.Add(missingGround + " cống thiếu cao độ đất ở ít nhất một điểm: không tính khối lượng hào cho các cống này.");
                if (negativeDepth > 0)
                    res.Notes.Add(negativeDepth + " cống có đoạn đáy hào cao hơn mặt đất: phần đó tính độ sâu = 0.");
                res.Notes.Add("Khối lượng hào là ước tính theo mặt cắt hình thang, chưa trừ hố móng giếng, chưa tính gia cố vách.");
            }
            return res;
        }

        private static PipeScheduleRow Row(TnPipe p, Dictionary<string, TnStructure> map, TrenchOptions t, out bool missing, out bool negative)
        {
            missing = false;
            negative = false;
            var flow = TnPipeMath.Flow(p, out _);
            bool rev = flow == TnFlow.NguocEndStart;
            var (up, down) = TnPipeMath.UpDown(p);
            double L = p.Length2D;
            var ground = TnPipeMath.GroundProfile(p, map);
            double? gStart = GroundAt(ground, 0), gEnd = GroundAt(ground, L);

            double bottomStart = p.StartInvert - p.WallThickness - t.BeddingThickness;
            double bottomEnd = p.EndInvert - p.WallThickness - t.BeddingThickness;
            double B = p.OuterDiameter + (2 * t.ExtraWidthEachSide);

            var row = new PipeScheduleRow
            {
                Network = p.Network, Name = p.Name, Handle = p.Handle, From = up, To = down,
                SizeName = p.SizeName, Material = p.Material, DiameterMm = p.DiameterMm, Length = L,
                SlopePermille = TnPipeMath.SlopePermille(p),
                InvertUp = rev ? p.EndInvert : p.StartInvert,
                InvertDown = rev ? p.StartInvert : p.EndInvert,
                GroundUp = rev ? gEnd : gStart,
                GroundDown = rev ? gStart : gEnd,
                TrenchWidth = t.Compute ? B : 0,
                MinCover = p.RefMinCover ?? TnPipeMath.MinCover(p, map, out _, out _, out _),
                MinCoverOnRefSurface = p.RefMinCover.HasValue,
                C3dMinCover = p.C3dMinCover,
                C3dReferenceSurface = p.C3dReferenceSurface,
            };
            if (gStart.HasValue) { var dS = gStart.Value - bottomStart; if (rev) row.DepthDown = dS; else row.DepthUp = dS; }
            if (gEnd.HasValue) { var dE = gEnd.Value - bottomEnd; if (rev) row.DepthUp = dE; else row.DepthDown = dE; }
            if (!t.Compute) return row;

            // Tích phân hình thang A(H) = B·H + m·H² theo các điểm lấy mẫu
            var pts = ground.Where(g => g.Distance >= -1e-6 && g.Distance <= L + 1e-6).ToList();
            if (pts.Count < 2 || pts.Any(g => !g.Z.HasValue))
            {
                missing = true;
            }
            else
            {
                double vol = 0;
                double? prevS = null, prevA = null;
                foreach (var g in pts)
                {
                    double bottom = TnPipeMath.Lerp(bottomStart, bottomEnd, g.Distance, L);
                    double h = g.Z!.Value - bottom;
                    if (h < 0) { negative = true; h = 0; }
                    double a = (B * h) + (t.SideSlope * h * h);
                    if (prevS.HasValue) vol += (g.Distance - prevS.Value) * (a + prevA!.Value) / 2;
                    prevS = g.Distance;
                    prevA = a;
                }
                row.CutVolume = vol;
            }

            row.BeddingVolume = B * t.BeddingThickness * L;
            bool circular = string.IsNullOrEmpty(p.Shape) || p.Shape.IndexOf("circ", StringComparison.OrdinalIgnoreCase) >= 0;
            double outerArea = circular ? Math.PI * p.OuterDiameter * p.OuterDiameter / 4 : p.OuterDiameter * p.OuterHeight;
            row.PipeVolume = outerArea * L;
            if (row.CutVolume.HasValue) row.BackfillVolume = Math.Max(0, row.CutVolume.Value - row.BeddingVolume - row.PipeVolume);
            return row;
        }

        private static double? GroundAt(List<TnGroundSample> g, double s)
        {
            if (g.Count == 0) return null;
            var best = g.OrderBy(x => Math.Abs(x.Distance - s)).First();
            return Math.Abs(best.Distance - s) < 0.01 ? best.Z : null;
        }

        /// <summary>Workbook 3 sheet: CONG, GIENG, TONG HOP.</summary>
        public static XlsxWorkbook ToWorkbook(PipeScheduleResult r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var wb = new XlsxWorkbook();

            var c = wb.AddSheet("CONG");
            c.TitleLines.Add("BẢNG THỐNG KÊ CỐNG THOÁT NƯỚC");
            c.Headers.AddRange(new[] { "STT", "Mạng", "Tên cống", "Từ giếng", "Đến giếng", "Cỡ cống", "Vật liệu", "D (mm)", "L (m)", "i (‰)",
                "CĐ đáy đầu (m)", "CĐ đáy cuối (m)", "CĐ đất đầu (m)", "CĐ đất cuối (m)", "Sâu đào đầu (m)", "Sâu đào cuối (m)", "B đáy hào (m)",
                "V đào (m³)", "V đệm (m³)", "V ống (m³)", "V đắp trả (m³)",
                "Chôn min (m)", "Chôn min C3D (m)", "Lệch (m)", "Mặt C3D" });
            int i = 1;
            foreach (var p in r.Pipes)
                c.AddRow(i++, p.Network, p.Name, p.From, p.To, p.SizeName, p.Material, p.DiameterMm, Round(p.Length, 2), Round(p.SlopePermille, 2),
                    Round(p.InvertUp, 3), Round(p.InvertDown, 3), Round(p.GroundUp, 3), Round(p.GroundDown, 3), Round(p.DepthUp, 2), Round(p.DepthDown, 2),
                    r.Trench.Compute ? Round(p.TrenchWidth, 2) : null, Round(p.CutVolume, 2),
                    r.Trench.Compute ? Round(p.BeddingVolume, 2) : null, r.Trench.Compute ? Round(p.PipeVolume, 2) : null, Round(p.BackfillVolume, 2),
                    Round(p.MinCover, 3), Round(p.C3dMinCover, 3),
                    p.MinCoverOnRefSurface && p.MinCover.HasValue && p.C3dMinCover.HasValue ? Round(p.MinCover.Value - p.C3dMinCover.Value, 3) : null, p.C3dReferenceSurface);
            var tot = c.AddRow(null, "TỔNG", null, null, null, null, null, null, Round(r.TotalLength, 2), null, null, null, null, null, null, null, null,
                r.Trench.Compute ? Round(r.TotalCut, 2) : null, r.Trench.Compute ? Round(r.TotalBedding, 2) : null,
                r.Trench.Compute ? Round(r.TotalPipeVolume, 2) : null, r.Trench.Compute ? Round(r.TotalBackfill, 2) : null);
            tot.Bold = true;
            c.FreezeRows = 1;
            c.Landscape = true;
            c.FitToWidth = true;
            for (int k = 8; k <= 20; k++) c.ColumnFormats[k] = "#,##0.00";
            c.ColumnFormats[10] = c.ColumnFormats[11] = c.ColumnFormats[12] = c.ColumnFormats[13] = "0.000";

            var g = wb.AddSheet("GIENG");
            g.TitleLines.Add("BẢNG THỐNG KÊ GIẾNG / HỐ GA");
            g.Headers.AddRange(new[] { "STT", "Mạng", "Tên giếng", "Loại", "Mô tả", "X (Bắc)", "Y (Đông)", "CĐ nắp", "CĐ đáy", "Chiều sâu (m)", "Số cống nối" });
            i = 1;
            foreach (var s in r.Structures)
                g.AddRow(i++, s.Network, s.Name, s.SizeName, s.Description, Round(s.Y, 3), Round(s.X, 3), Round(s.Rim, 3), Round(s.Sump, 3), Round(s.Depth, 2), s.PipeCount);
            g.FreezeRows = 1;
            g.ColumnFormats[5] = g.ColumnFormats[6] = "#,##0.000";
            g.ColumnFormats[7] = g.ColumnFormats[8] = "0.000";
            g.ColumnFormats[9] = "0.00";

            var t = wb.AddSheet("TONG HOP");
            t.TitleLines.Add("TỔNG HỢP KHỐI LƯỢNG THOÁT NƯỚC");
            t.Headers.AddRange(new[] { "Hạng mục", "Cỡ / loại", "Vật liệu", "Đơn vị", "Số lượng", "Khối lượng" });
            foreach (var s in r.PipeSummary)
                t.AddRow("Cống", s.SizeName, s.Material, "m", s.Count, Round(s.Length, 2));
            foreach (var s in r.StructureSummary)
                t.AddRow("Giếng / hố ga", s.SizeName, null, "cái", s.Count, s.Count);
            if (r.Trench.Compute)
            {
                t.AddRow("Đào hào", null, null, "m³", null, Round(r.TotalCut, 2));
                t.AddRow("Đệm đáy ống", null, null, "m³", null, Round(r.TotalBedding, 2));
                t.AddRow("Đắp trả hào", null, null, "m³", null, Round(r.TotalBackfill, 2));
                t.AddRow("Tham số hào: mở rộng mỗi bên " + r.Trench.ExtraWidthEachSide + " m, đệm " + r.Trench.BeddingThickness + " m, mái m = " + r.Trench.SideSlope);
            }
            foreach (var n in r.Notes) t.AddRow("Ghi chú: " + n);
            t.ColumnFormats[5] = "#,##0.00";
            return wb;
        }

        private static object? Round(double? v, int d) => v.HasValue ? (object)Math.Round(v.Value, d) : null;
    }

    /// <summary>So sánh tên có số theo thứ tự tự nhiên: G2 trước G10.</summary>
    public sealed class NaturalComparer : IComparer<string?>
    {
        public static readonly NaturalComparer Instance = new NaturalComparer();

        public int Compare(string? a, string? b)
        {
            a ??= string.Empty;
            b ??= string.Empty;
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int si = i, sj = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string na = a.Substring(si, i - si).TrimStart('0'), nb = b.Substring(sj, j - sj).TrimStart('0');
                    if (na.Length != nb.Length) return na.Length.CompareTo(nb.Length);
                    int c = string.CompareOrdinal(na, nb);
                    if (c != 0) return c;
                }
                else
                {
                    int c = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));
                    if (c != 0) return c;
                    i++;
                    j++;
                }
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }
    }
}
