using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using YFaster.Core.Export;
using YFaster.Core.ThoatNuoc;

namespace YFaster.Core.CapNuoc
{
    [Description("Tham số lệnh YT_CN_THONGKE: thống kê ống, phụ kiện, thiết bị và khối lượng hào cấp nước.")]
    public sealed class WaterScheduleInput
    {
        [Description("Tên Pressure Network; rỗng = mọi mạng.")] public List<string> NetworkNames { get; set; } = new List<string>();
        [Description("true = chiều dài bằng (2D); false = chiều dài 3D giữa tâm hai phụ kiện.")] public bool Use2DLength { get; set; }
        [Description("Mặt đất để tính khối lượng hào; rỗng = mặt tham chiếu của từng ống.")] public string? GroundSurfaceName { get; set; }
        [Description("Khoảng cách lấy mẫu cao độ đất dọc ống (m).")] public double SampleStep { get; set; } = 5;
        public TrenchOptions Trench { get; set; } = new TrenchOptions();
        [Description("Loại người dùng gán cho từng họ phụ kiện; ưu tiên hơn loại tự nhận.")] public List<CnKindRule> KindRules { get; set; } = new List<CnKindRule>();
        [Description("Kèm bảng thuộc tính gốc trong Part Data (mỗi họ một mẫu) để đối chiếu catalog.")] public bool IncludeRawProperties { get; set; }
        [Description("Đường dẫn .xlsx để ghi; rỗng = không ghi.")] public string? ExcelPath { get; set; }
    }

    [Description("Một dòng bảng ống.")]
    public sealed class WaterPipeRow
    {
        public string Network { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Handle { get; set; } = string.Empty;
        public string StartNode { get; set; } = string.Empty;
        public string EndNode { get; set; } = string.Empty;
        public int DiameterMm { get; set; }
        [Description("Vật liệu; rỗng = không đọc được từ Civil 3D.")] public string Material { get; set; } = string.Empty;
        [Description("Chiều dài theo cách đo đã chọn (m).")] public double Length { get; set; }
        [Description("Độ sâu chôn nhỏ nhất tới đỉnh ngoài ống (m); null = ống chưa gán mặt tham chiếu.")] public double? MinCover { get; set; }
        public double? MaxCover { get; set; }
        [Description("Khối lượng đào hào (m³); null = thiếu cao độ đất.")] public double? CutVolume { get; set; }
        public double? BeddingVolume { get; set; }
        public double? PipeVolume { get; set; }
        public double? BackfillVolume { get; set; }
        [Description("Điểm giữa ống, tọa độ bản vẽ x.")] public double MidX { get; set; }
        [Description("Điểm giữa ống, tọa độ bản vẽ y.")] public double MidY { get; set; }
    }

    [Description("Một dòng bảng phụ kiện (gộp theo loại, cỡ, góc).")]
    public sealed class WaterFittingRow
    {
        public CnPartKind Kind { get; set; }
        public string Size { get; set; } = string.Empty;
        public double? AngleDeg { get; set; }
        public int Count { get; set; }
        [Description("Tên họ phụ kiện, chỉ ghi khi chưa phân loại.")] public string Note { get; set; } = string.Empty;
        [Description("Khóa để gán loại qua KindRules, chỉ ghi khi chưa phân loại.")] public string Key { get; set; } = string.Empty;
    }

    [Description("Một thiết bị: van, trụ cứu hỏa, đồng hồ.")]
    public sealed class WaterDeviceRow
    {
        public CnPartKind Kind { get; set; }
        public string Network { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Handle { get; set; } = string.Empty;
        public string Size { get; set; } = string.Empty;
        [Description("Tọa độ bản vẽ x (Đông).")] public double X { get; set; }
        [Description("Tọa độ bản vẽ y (Bắc).")] public double Y { get; set; }
        public double Z { get; set; }
        public string Note { get; set; } = string.Empty;
        [Description("Khóa để gán loại qua KindRules, chỉ ghi khi chưa phân loại.")] public string Key { get; set; } = string.Empty;
    }

    [Description("Chiều dài ống theo DN và vật liệu.")]
    public sealed class WaterPipeSummary
    {
        public int DiameterMm { get; set; }
        public string Material { get; set; } = string.Empty;
        public int Count { get; set; }
        public double Length { get; set; }
    }

    [Description("Số lượng theo loại.")]
    public sealed class WaterKindSummary
    {
        public CnPartKind Kind { get; set; }
        public bool IsDevice { get; set; }
        public int Count { get; set; }
    }

    [Description("Kết quả lệnh YT_CN_THONGKE.")]
    public sealed class WaterScheduleResult
    {
        public bool Use2DLength { get; set; }
        public List<WaterPipeRow> Pipes { get; set; } = new List<WaterPipeRow>();
        public List<WaterFittingRow> Fittings { get; set; } = new List<WaterFittingRow>();
        public List<WaterDeviceRow> Devices { get; set; } = new List<WaterDeviceRow>();
        public List<WaterPipeSummary> PipeSummary { get; set; } = new List<WaterPipeSummary>();
        public List<WaterKindSummary> KindSummary { get; set; } = new List<WaterKindSummary>();
        public double TotalLength { get; set; }
        public TrenchOptions Trench { get; set; } = new TrenchOptions();
        [Description("Số ống tính được khối lượng hào.")] public int TrenchPipeCount { get; set; }
        public double TotalCut { get; set; }
        public double TotalBedding { get; set; }
        public double TotalPipeVolume { get; set; }
        public double TotalBackfill { get; set; }
        public List<CnRawProperty> RawProperties { get; set; } = new List<CnRawProperty>();
        public List<string> Notes { get; set; } = new List<string>();
        public string ExcelPath { get; set; } = string.Empty;
    }

    /// <summary>Logic thống kê mạng cấp nước (YT_CN_THONGKE), không cần Civil 3D.</summary>
    public static class WaterSchedule
    {
        public const string NoMaterial = "(chưa rõ)";

        public static string LengthNote(bool use2D) => use2D
            ? "Chiều dài: đo bằng (2D) giữa tâm hai phụ kiện."
            : "Chiều dài: đo 3D giữa tâm hai phụ kiện.";

        public static WaterScheduleResult Build(IEnumerable<CnPipe> pipes, IEnumerable<CnPart> parts, WaterScheduleInput? input)
        {
            if (pipes == null) throw new ArgumentNullException(nameof(pipes));
            if (parts == null) throw new ArgumentNullException(nameof(parts));
            input ??= new WaterScheduleInput();
            var t = input.Trench ?? new TrenchOptions();
            if (t.ExtraWidthEachSide < 0 || t.BeddingThickness < 0 || t.SideSlope < 0)
                throw new ArgumentException("Tham số hào (mở rộng, đệm, hệ số mái) không được âm.");

            var res = new WaterScheduleResult { Use2DLength = input.Use2DLength, Trench = t };
            var cmp = StringComparer.CurrentCultureIgnoreCase;
            var pl = pipes.Where(p => p != null).ToList();
            int negative = 0;
            foreach (var p in pl)
            {
                res.Pipes.Add(Row(p, input.Use2DLength, t, out bool neg));
                if (neg) negative++;
            }
            res.Pipes = res.Pipes.OrderBy(r => r.Network, cmp).ThenBy(r => r.Name, NaturalComparer.Instance).ToList();
            res.TotalLength = res.Pipes.Sum(r => r.Length);
            res.PipeSummary = res.Pipes.GroupBy(r => r.DiameterMm + "\u0001" + r.Material, StringComparer.OrdinalIgnoreCase)
                .Select(g => new WaterPipeSummary { DiameterMm = g.First().DiameterMm, Material = g.First().Material, Count = g.Count(), Length = g.Sum(r => r.Length) })
                .OrderBy(s => s.DiameterMm).ThenBy(s => s.Material, cmp).ToList();

            var fittings = new List<(CnPart Part, CnPartKind Kind)>();
            foreach (var p in parts.Where(p => p != null))
            {
                var kind = CnClassifier.Classify(p, input.KindRules);
                if (!CnClassifier.IsDevice(p, kind)) { fittings.Add((p, kind)); continue; }
                res.Devices.Add(new WaterDeviceRow
                {
                    Kind = kind, Network = p.Network, Name = p.Name, Handle = p.Handle, Size = CnClassifier.SizeText(p.PortDiametersMm),
                    X = p.X, Y = p.Y, Z = p.Z, Note = kind == CnPartKind.ChuaPhanLoai ? FamilyOf(p) : string.Empty,
                    Key = kind == CnPartKind.ChuaPhanLoai ? CnClassifier.Key(p) : string.Empty,
                });
            }
            res.Devices = res.Devices.OrderBy(d => Order(d.Kind)).ThenBy(d => d.Network, cmp).ThenBy(d => d.Name, NaturalComparer.Instance).ToList();
            res.Fittings = fittings
                .Select(f => new
                {
                    f.Kind,
                    Size = CnClassifier.SizeText(f.Part.PortDiametersMm),
                    Angle = f.Part.AngleDeg.HasValue && (f.Kind == CnPartKind.Cut || f.Kind == CnPartKind.ChuaPhanLoai) ? Math.Round(f.Part.AngleDeg.Value, 1) : (double?)null,
                    Note = f.Kind == CnPartKind.ChuaPhanLoai ? FamilyOf(f.Part) : string.Empty,
                    Key = f.Kind == CnPartKind.ChuaPhanLoai ? CnClassifier.Key(f.Part) : string.Empty,
                    Max = f.Part.PortDiametersMm.DefaultIfEmpty(0).Max(),
                })
                .GroupBy(f => (f.Kind, f.Size, f.Angle, f.Note, f.Key))
                .OrderBy(g => Order(g.Key.Kind)).ThenBy(g => g.First().Max).ThenBy(g => g.Key.Size, NaturalComparer.Instance).ThenBy(g => g.Key.Angle ?? 0).ThenBy(g => g.Key.Note, cmp)
                .Select(g => new WaterFittingRow { Kind = g.Key.Kind, Size = g.Key.Size, AngleDeg = g.Key.Angle, Note = g.Key.Note, Key = g.Key.Key, Count = g.Count() })
                .ToList();

            res.KindSummary = res.Fittings.GroupBy(f => f.Kind).Select(g => new WaterKindSummary { Kind = g.Key, Count = g.Sum(x => x.Count) })
                .Concat(res.Devices.GroupBy(d => d.Kind).Select(g => new WaterKindSummary { Kind = g.Key, IsDevice = true, Count = g.Count() }))
                .ToList();

            Notes(res, pl, t, negative);
            return res;
        }

        private static WaterPipeRow Row(CnPipe p, bool use2D, TrenchOptions t, out bool negative)
        {
            negative = false;
            double plan = CnMath.PlanLength(p);
            var mid = CnMath.PointAt(p, plan / 2);
            var row = new WaterPipeRow
            {
                Network = p.Network ?? string.Empty, Name = p.Name, Handle = p.Handle, StartNode = p.StartNode, EndNode = p.EndNode,
                DiameterMm = p.DiameterMm, Material = (p.Material ?? string.Empty).Trim(), Length = use2D ? p.Length2D : p.Length3D,
                MidX = mid.X, MidY = mid.Y,
            };

            if (!string.IsNullOrEmpty(p.ReferenceSurface))
            {
                double r = p.OuterDiameter / 2;
                // Ống ra ngoài mặt một phần: để trống, vì chỗ nông nhất có thể nằm ở phần không có cao độ
                var covers = p.CoverGround.Any(g => !g.Z.HasValue) ? new List<double>() : p.CoverGround.Select(g => g.Z!.Value - TnPipeMath.Lerp(p.StartZ, p.EndZ, g.Distance, plan) - r).ToList();
                row.MinCover = p.C3dMinCover ?? (covers.Count > 0 ? covers.Min() : (double?)null);
                row.MaxCover = p.C3dMaxCover ?? (covers.Count > 0 ? covers.Max() : (double?)null);
            }

            if (!t.Compute) return row;
            double B = p.OuterDiameter + (2 * t.ExtraWidthEachSide);
            var ground = p.TrenchGround.OrderBy(g => g.Distance).ToList();
            row.CutVolume = TrenchMath.CutVolume(ground, d => TnPipeMath.Lerp(p.StartZ, p.EndZ, d, plan) - (p.OuterDiameter / 2) - t.BeddingThickness, B, t.SideSlope, out negative);
            if (!row.CutVolume.HasValue) return row; // thiếu mặt đất: để trống cả nhóm, tránh tổng đệm/đắp không khớp tổng đào
            // Hào đào suốt qua phụ kiện: quy về chiều dài bằng giữa tâm hai phụ kiện, để khớp với chiều dài ống trong bảng
            double length = p.Length2D > 0 ? p.Length2D : plan;
            if (plan > 1e-9) row.CutVolume *= length / plan;
            row.BeddingVolume = B * t.BeddingThickness * length;
            row.PipeVolume = Math.PI * p.OuterDiameter * p.OuterDiameter / 4 * length;
            row.BackfillVolume = Math.Max(0, row.CutVolume.Value - row.BeddingVolume.Value - row.PipeVolume.Value);
            return row;
        }

        private static void Notes(WaterScheduleResult res, List<CnPipe> pipes, TrenchOptions t, int negative)
        {
            res.Notes.Add(LengthNote(res.Use2DLength));
            int noMat = res.Pipes.Count(r => r.Material.Length == 0);
            if (noMat > 0) res.Notes.Add(noMat + " ống không đọc được vật liệu từ Civil 3D: ghi " + NoMaterial + " ở bảng tổng hợp.");
            int noDn = res.Pipes.Count(r => r.DiameterMm <= 0);
            if (noDn > 0) res.Notes.Add(noDn + " ống không đọc được đường kính.");
            int unknown = res.KindSummary.Where(k => k.Kind == CnPartKind.ChuaPhanLoai).Sum(k => k.Count);
            if (unknown > 0) res.Notes.Add(unknown + " phụ kiện/thiết bị chưa phân loại: gán loại trong hộp thoại rồi chạy lại.");
            int noRef = pipes.Count(p => string.IsNullOrEmpty(p.ReferenceSurface));
            if (noRef > 0) res.Notes.Add(noRef + " ống chưa gán mặt tham chiếu (Reference Surface): để trống độ sâu chôn.");
            int noCover = res.Pipes.Count(r => !r.MinCover.HasValue) - noRef;
            if (noCover > 0) res.Notes.Add(noCover + " ống có mặt tham chiếu nhưng nằm ngoài mặt (cả ống hoặc một phần): để trống độ sâu chôn.");
            if (!t.Compute) return;

            var ok = res.Pipes.Where(r => r.CutVolume.HasValue).ToList();
            res.TrenchPipeCount = ok.Count;
            res.TotalCut = ok.Sum(r => r.CutVolume!.Value);
            res.TotalBedding = ok.Sum(r => r.BeddingVolume ?? 0);
            res.TotalPipeVolume = ok.Sum(r => r.PipeVolume ?? 0);
            res.TotalBackfill = ok.Sum(r => r.BackfillVolume ?? 0);
            int missing = res.Pipes.Count - ok.Count;
            if (missing > 0) res.Notes.Add(missing + " ống thiếu cao độ đất: để trống khối lượng hào, tổng khối lượng chưa gồm các ống này.");
            if (negative > 0) res.Notes.Add(negative + " ống có đoạn đáy hào cao hơn mặt đất: phần đó tính độ sâu = 0.");
            int curved = pipes.Count(p => p.VerticalCurve);
            if (curved > 0) res.Notes.Add(curved + " ống cong đứng: khối lượng hào tính gần đúng theo đường thẳng nối hai đầu.");
            if (ok.Count > 0)
            {
                if (t.ExtraWidthEachSide <= 0 && t.BeddingThickness <= 0 && t.SideSlope <= 0)
                    res.Notes.Add("Tham số hào đang để 0: bề rộng hào bằng đường kính ngoài ống, chưa phải khối lượng thi công.");
                res.Notes.Add("Khối lượng hào là ước tính theo mặt cắt hình thang dọc ống; chưa tính hố van, gối đỡ và gia cố vách.");
            }
        }

        /// <summary>Workbook 4 sheet ỐNG, PHỤ KIỆN, THIẾT BỊ, TỔNG HỢP (thêm THUỘC TÍNH GỐC nếu có yêu cầu).</summary>
        public static XlsxWorkbook ToWorkbook(WaterScheduleResult r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var wb = new XlsxWorkbook();
            var s = wb.AddSheet("ỐNG");
            s.TitleLines.Add("BẢNG THỐNG KÊ ỐNG CẤP NƯỚC");
            s.TitleLines.Add(LengthNote(r.Use2DLength));
            s.Headers.AddRange(new[] { "STT", "Mạng", "Tên ống", "Nút đầu", "Nút cuối", "DN (mm)", "Vật liệu", "Chiều dài (m)", "Chôn min (m)", "Chôn max (m)" });
            if (r.Trench.Compute) s.Headers.AddRange(new[] { "V đào (m³)", "V đệm (m³)", "V ống (m³)", "V đắp trả (m³)" });
            int i = 1;
            foreach (var p in r.Pipes)
            {
                var v = new List<object?> { i++, p.Network, p.Name, p.StartNode, p.EndNode, Dn(p.DiameterMm), p.Material, R(p.Length, 2), R(p.MinCover, 2), R(p.MaxCover, 2) };
                if (r.Trench.Compute) v.AddRange(new[] { R(p.CutVolume, 2), R(p.BeddingVolume, 2), R(p.PipeVolume, 2), R(p.BackfillVolume, 2) });
                s.AddRow(v.ToArray());
            }
            var tot = new List<object?> { null, "TỔNG", null, null, null, null, null, R(r.TotalLength, 2), null, null };
            if (r.Trench.Compute && r.TrenchPipeCount > 0)
                tot.AddRange(new[] { R(r.TotalCut, 2), R(r.TotalBedding, 2), R(r.TotalPipeVolume, 2), R(r.TotalBackfill, 2) });
            s.AddRow(tot.ToArray()).Bold = true;
            for (int k = 7; k <= 13; k++) s.ColumnFormats[k] = "#,##0.00";
            Page(s);

            s = wb.AddSheet("PHỤ KIỆN");
            s.TitleLines.Add("BẢNG THỐNG KÊ PHỤ KIỆN");
            s.Headers.AddRange(new[] { "STT", "Loại", "Cỡ", "Góc (độ)", "Số lượng", "Ghi chú" });
            i = 1;
            foreach (var f in r.Fittings) s.AddRow(i++, CnClassifier.KindText(f.Kind), f.Size, f.AngleDeg, f.Count, f.Note);
            s.AddRow(null, "TỔNG", null, null, r.Fittings.Sum(f => f.Count), null).Bold = true;
            Page(s);

            s = wb.AddSheet("THIẾT BỊ");
            s.TitleLines.Add("BẢNG THỐNG KÊ VAN, TRỤ CỨU HỎA, ĐỒNG HỒ");
            s.Headers.AddRange(new[] { "STT", "Loại", "Mạng", "Tên", "Cỡ", "X (Bắc)", "Y (Đông)", "Cao độ (m)", "Ghi chú" });
            i = 1;
            foreach (var d in r.Devices) s.AddRow(i++, CnClassifier.KindText(d.Kind), d.Network, d.Name, d.Size, R(d.Y, 3), R(d.X, 3), R(d.Z, 3), d.Note);
            s.ColumnFormats[5] = s.ColumnFormats[6] = "#,##0.000";
            s.ColumnFormats[7] = "0.000";
            Page(s);

            s = wb.AddSheet("TỔNG HỢP");
            s.TitleLines.Add("TỔNG HỢP KHỐI LƯỢNG CẤP NƯỚC");
            s.TitleLines.Add(LengthNote(r.Use2DLength));
            s.Headers.AddRange(SummaryHeaders);
            foreach (var row in SummaryRows(r)) s.AddRow(row);
            foreach (var n in r.Notes) s.AddRow("Ghi chú: " + n);
            Page(s);

            if (r.RawProperties.Count > 0)
            {
                s = wb.AddSheet("THUỘC TÍNH GỐC");
                s.TitleLines.Add("THUỘC TÍNH PART DATA TRONG CIVIL 3D (mỗi họ một mẫu)");
                s.Headers.AddRange(new[] { "Nhóm", "Họ (Part Family)", "Name", "Display Name", "Giá trị" });
                foreach (var p in r.RawProperties) s.AddRow(p.Category, p.Family, p.Name, p.DisplayName, p.Value);
                Page(s);
            }
            return wb;
        }

        public static readonly string[] SummaryHeaders = { "Hạng mục", "Cỡ", "Vật liệu", "Đơn vị", "Khối lượng" };

        /// <summary>Các dòng tổng hợp, dùng chung cho Excel và thẻ Tổng hợp trên màn hình.</summary>
        public static List<object?[]> SummaryRows(WaterScheduleResult r)
        {
            var rows = new List<object?[]>();
            foreach (var p in r.PipeSummary)
                rows.Add(new[] { "Ống cấp nước", p.DiameterMm > 0 ? "DN" + p.DiameterMm.ToString(CultureInfo.InvariantCulture) : null,
                                 p.Material.Length > 0 ? p.Material : NoMaterial, "m", R(p.Length, 2) });
            rows.Add(new[] { "Tổng chiều dài ống", null, null, "m", R(r.TotalLength, 2) });
            foreach (var k in r.KindSummary)
                rows.Add(new object?[] { CnClassifier.KindText(k.Kind) + (k.Kind == CnPartKind.ChuaPhanLoai ? (k.IsDevice ? " (thiết bị)" : " (phụ kiện)") : string.Empty), null, null, "cái", k.Count });
            if (r.Trench.Compute && r.TrenchPipeCount > 0)
            {
                rows.Add(new[] { "Đào hào", null, null, "m³", R(r.TotalCut, 2) });
                rows.Add(new[] { "Đệm đáy ống", null, null, "m³", R(r.TotalBedding, 2) });
                rows.Add(new[] { "Đắp trả hào", null, null, "m³", R(r.TotalBackfill, 2) });
                rows.Add(new object?[] { "Tham số hào: mở rộng mỗi bên " + N(r.Trench.ExtraWidthEachSide) + " m, đệm " + N(r.Trench.BeddingThickness) + " m, mái m = " + N(r.Trench.SideSlope), null, null, null, null });
            }
            return rows;
        }

        private static string FamilyOf(CnPart p)
            => !string.IsNullOrWhiteSpace(p.Family) ? p.Family.Trim() : !string.IsNullOrWhiteSpace(p.Description) ? p.Description.Trim() : p.PartType;

        /// <summary>Chưa phân loại xếp cuối.</summary>
        private static int Order(CnPartKind k) => k == CnPartKind.ChuaPhanLoai ? int.MaxValue : (int)k;

        private static object? Dn(int mm) => mm > 0 ? (object)mm : null;

        private static string N(double v) => v.ToString("0.###", CultureInfo.CurrentCulture);

        private static object? R(double? v, int d) => v.HasValue ? (object)Math.Round(v.Value, d) : null;

        private static void Page(XlsxSheet s)
        {
            s.FreezeRows = 1;
            s.Landscape = true;
            s.FitToWidth = true;
        }
    }
}
