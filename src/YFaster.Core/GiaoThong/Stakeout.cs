using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using YFaster.Core.Export;

namespace YFaster.Core.GiaoThong
{
    /// <summary>Loại cọc. Giá trị nhỏ được ưu tiên đặt tên khi nhiều cọc trùng lý trình.</summary>
    public enum StakeKind
    {
        /// <summary>Cọc Km (bội số 1000 m).</summary>
        Km = 0,
        /// <summary>Cọc trăm mét H1..H9.</summary>
        H = 1,
        /// <summary>Tiếp đầu TĐ.</summary>
        TiepDau = 2,
        /// <summary>Nối đầu NĐ (đầu cung tròn khi có chuyển tiếp).</summary>
        NoiDau = 3,
        /// <summary>Điểm giữa đường cong P.</summary>
        GiuaCong = 4,
        /// <summary>Nối cuối NC.</summary>
        NoiCuoi = 5,
        /// <summary>Tiếp cuối TC.</summary>
        TiepCuoi = 6,
        /// <summary>Cọc người dùng thêm (cống, cầu, giao cắt...).</summary>
        BoSung = 7,
        /// <summary>Đầu tuyến.</summary>
        DauTuyen = 8,
        /// <summary>Cuối tuyến.</summary>
        CuoiTuyen = 9,
        /// <summary>Cọc chi tiết rải đều.</summary>
        ChiTiet = 10,
        /// <summary>Sample Line người dùng tự tạo/sửa (không do YFaster rải), đọc khi xuất bảng.</summary>
        SampleLine = 11,
        /// <summary>Cọc nút giao: giao tim hai tuyến (tự phát sinh).</summary>
        NutGiao = 12,
        /// <summary>Cọc đầu/cuối bó vỉa (tiếp điểm cung bó vỉa tại nút giao, tự phát sinh).</summary>
        BoVia = 13,
    }

    [Description("Một tuyến cần rải cọc: tên tuyến, trắc dọc thiết kế, nhóm Sample Line.")]
    public sealed class StakeoutTarget
    {
        [Description("Tên tuyến (Alignment).")] public string AlignmentName { get; set; } = string.Empty;
        [Description("Tên trắc dọc thiết kế (Profile) của tuyến để lấy cao độ thiết kế. Bỏ trống = không lấy.")] public string? ProfileName { get; set; }
        [Description("Tên Sample Line Group. Chưa có thì tạo mới trên tuyến. Bỏ trống = \"<tên tuyến> - Cọc\".")]
        public string? SampleLineGroupName { get; set; }
    }

    [Description("Cọc người dùng thêm: tên và lý trình.")]
    public sealed class ExtraStake
    {
        [Description("Tên cọc, ví dụ C.Cống1.")] public string Name { get; set; } = string.Empty;
        [Description("Lý trình (m).")] public double Station { get; set; }
        [Description("Tuyến của cọc. Bỏ trống = tuyến duy nhất đang rải (rải nhiều tuyến thì cọc không ghi tuyến bị bỏ).")]
        public string? AlignmentName { get; set; }
        [Description("Loại cọc. Bỏ trống = BoSung. NutGiao/BoVia: cọc nút giao tự phát sinh.")] public StakeKind? Kind { get; set; }
        [Description("Ghi chú (ví dụ tuyến giao). Không bắt buộc.")] public string? Note { get; set; }
    }

    [Description("Tham số YT_GT_COC: rải cọc thành Sample Line trên một hoặc nhiều tuyến cùng lúc (cùng quy tắc cọc, cùng style).")]
    public sealed class StakeoutInput
    {
        [Description("Các tuyến cần rải cọc, mỗi tuyến một trắc dọc và một nhóm Sample Line.")]
        public List<StakeoutTarget> Alignments { get; set; } = new List<StakeoutTarget>();
        [Description("Cũ, giữ để tương thích: một tuyến. Alignments rỗng thì dùng AlignmentName/ProfileName/SampleLineGroupName làm tuyến duy nhất.")]
        public string? AlignmentName { get; set; }
        [Description("Cũ, giữ để tương thích: trắc dọc của AlignmentName.")] public string? ProfileName { get; set; }
        [Description("Cũ, giữ để tương thích: nhóm Sample Line của AlignmentName.")] public string? SampleLineGroupName { get; set; }

        /// <summary>Danh sách tuyến thực dùng: Alignments (bỏ dòng rỗng, gộp tên trùng), hoặc tuyến đơn dạng cũ.</summary>
        public List<StakeoutTarget> EffectiveTargets()
        {
            var list = (Alignments ?? new List<StakeoutTarget>()).Where(t => t != null && !string.IsNullOrWhiteSpace(t.AlignmentName))
                .GroupBy(t => t.AlignmentName.Trim(), StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            if (list.Count == 0 && !string.IsNullOrWhiteSpace(AlignmentName))
                list.Add(new StakeoutTarget { AlignmentName = AlignmentName!.Trim(), ProfileName = ProfileName, SampleLineGroupName = SampleLineGroupName });
            return list;
        }
        [Description("Tên mặt tự nhiên (Surface) để lấy cao độ tự nhiên tại cọc và lấy mẫu trong nhóm. Bỏ trống = không lấy.")] public string? SurfaceName { get; set; }
        [Description("Khoảng cách cọc chi tiết trên đoạn thẳng (m), rải theo bội số lý trình. 0 = không rải.")] public double DetailInterval { get; set; } = 20;
        [Description("Khoảng cách cọc chi tiết trong đường cong (m). Bỏ trống = bằng DetailInterval. 0 = không rải trong cong.")] public double? CurveInterval { get; set; }
        [Description("Rải cọc Km (bội số 1000 m).")] public bool IncludeKm { get; set; } = true;
        [Description("Rải cọc H1..H9 (bội số 100 m).")] public bool IncludeH { get; set; } = true;
        [Description("Rải cọc chủ yếu đường cong TĐ, NĐ, P, NC, TC.")] public bool IncludeCurvePoints { get; set; } = true;
        [Description("Thêm cọc đầu tuyến, cuối tuyến.")] public bool IncludeStartEnd { get; set; } = true;
        [Description("Tiền tố tên cọc chi tiết, đánh số liên tục theo lý trình (C1, C2...). Rỗng = chỉ số (1, 2...).")] public string DetailPrefix { get; set; } = "C";
        [Description("Cọc bổ sung (cống, cầu, giao cắt...), mỗi cọc ghi tuyến của nó.")] public List<ExtraStake> ExtraStakes { get; set; } = new List<ExtraStake>();
        [Description("Tạo cọc là đối tượng Sample Line của Civil 3D (cọc động, theo tuyến). False = chỉ tính danh sách cọc.")]
        public bool CreateSampleLines { get; set; } = true;
        [Description("Tên Sample Line Style có trong bản vẽ/template. Bỏ trống = style mặc định của Civil 3D. Áp cho cả cọc tạo lại.")]
        public string? SampleLineStyleName { get; set; }
        [Description("Tên Sample Line Label Style. Nhóm chưa có nhãn thì tạo nhãn; đã có thì đổi nhãn sang style này. Bỏ trống = giữ nguyên nhãn đang có.")]
        public string? LabelStyleName { get; set; }
        [Description("Xóa mọi nhãn Sample Line của nhóm (bỏ qua LabelStyleName).")] public bool RemoveLabels { get; set; }
        [Description("Tên Sample Line dạng \"<tuyến> - <cọc>\" (Civil 3D không cho trùng tên Sample Line trong cả bản vẽ). False = chỉ tên cọc, trùng với tuyến khác mới thêm tên tuyến. Tên cọc trong bảng tọa độ không đổi.")]
        public bool SampleLineNameWithAlignment { get; set; } = true;
        [Description("Bề rộng lấy mẫu bên trái tim tuyến (m).")] public double SwathLeft { get; set; } = 20;
        [Description("Bề rộng lấy mẫu bên phải tim tuyến (m).")] public double SwathRight { get; set; } = 20;
        [Description("Lấy mẫu mặt SurfaceName trong nhóm (để sau này tạo trắc ngang).")] public bool SampleSurface { get; set; } = true;
        [Description("Xóa Sample Line do YFaster tạo trước đó trong cùng nhóm trước khi tạo lại. Sample Line người dùng tự tạo được giữ.")]
        public bool ReplaceOld { get; set; } = true;

        [Description("Tự phát sinh cọc nút giao tại điểm giao tim tuyến với mọi tuyến tim khác trong bản vẽ (kể cả tuyến không rải, nút chữ T).")]
        public bool AutoIntersections { get; set; }
        [Description("Tự phát sinh cọc đầu/cuối bó vỉa: chiếu hai đầu cung bó vỉa (Curb Return của Civil 3D và cung trên CurbLayer) về tim tuyến gần nhất.")]
        public bool AutoCurbReturns { get; set; }
        [Description("Layer chứa cung bó vỉa (ARC hoặc đoạn cung của polyline). Bỏ trống = chỉ dùng tuyến Curb Return của Civil 3D.")]
        public string? CurbLayer { get; set; }
        [Description("Khoảng cách lớn nhất (m) từ đầu cung bó vỉa tới tim tuyến để nhận là bó vỉa của tuyến đó.")]
        public double JunctionMaxOffset { get; set; } = 30;
        [Description("Bán kính lớn nhất (m) của cung bó vỉa trên CurbLayer (cung lớn hơn coi là đường cong tuyến, bỏ).")]
        public double CurbMaxRadius { get; set; } = 50;
        [Description("Tiền tố tên cọc giao tim tuyến, đánh số theo lý trình (NG1, NG2...).")] public string IntersectionPrefix { get; set; } = "NG";
        [Description("Tiền tố tên cọc đầu/cuối bó vỉa (BV1, BV2...).")] public string CurbPrefix { get; set; } = "BV";
    }

    [Description("Một cọc.")]
    public sealed class StakeRow
    {
        [Description("Số thứ tự, từ 1.")] public int No { get; set; }
        [Description("Tên cọc.")] public string Name { get; set; } = string.Empty;
        public StakeKind Kind { get; set; }
        [Description("Lý trình (m).")] public double Station { get; set; }
        [Description("Lý trình dạng Km0+000.00.")] public string StationText { get; set; } = string.Empty;
        [Description("Khoảng cách lẻ tới cọc trước (m).")] public double Distance { get; set; }
        [Description("Khoảng cách cộng dồn từ đầu tuyến (m).")] public double Cumulative { get; set; }
        [Description("X (Bắc).")] public double Northing { get; set; }
        [Description("Y (Đông).")] public double Easting { get; set; }
        [Description("Cao độ tự nhiên (m), null nếu không lấy hoặc ngoài mặt.")] public double? ExistingZ { get; set; }
        [Description("Cao độ thiết kế (m), null nếu không lấy hoặc ngoài trắc dọc.")] public double? DesignZ { get; set; }
        [Description("Chênh cao TK − TN (m), dương = đắp. Null khi thiếu một trong hai cao độ.")] public double? Height { get; set; }

        /// <summary>Tính lại <see cref="Height"/> từ ExistingZ, DesignZ.</summary>
        public void UpdateHeight() => Height = ExistingZ.HasValue && DesignZ.HasValue ? DesignZ - ExistingZ : null;
        [Description("Tên khác trùng lý trình, ghi chú.")] public string Note { get; set; } = string.Empty;
        [Description("Tên Sample Line (duy nhất trong nhóm; cọc H trùng tên ở km khác thêm hậu tố Km).")] public string SampleLineName { get; set; } = string.Empty;
    }

    [Description("Cọc của một tuyến (kết quả rải cọc hoặc đọc lại để xuất bảng).")]
    public sealed class StakeoutResult
    {
        public string AlignmentName { get; set; } = string.Empty;
        [Description("Trắc dọc đã lấy cao độ thiết kế (rỗng = không lấy).")] public string ProfileName { get; set; } = string.Empty;
        [Description("Lý trình đầu tuyến (m).")] public double StartStation { get; set; }
        [Description("Lý trình cuối tuyến (m).")] public double EndStation { get; set; }
        public List<StakeRow> Stakes { get; set; } = new List<StakeRow>();
        [Description("Số đường cong (đỉnh) trên tuyến.")] public int CurveCount { get; set; }
        [Description("Tên Sample Line Group đã dùng.")] public string SampleLineGroupName { get; set; } = string.Empty;
        [Description("Số Sample Line đã tạo.")] public int CreatedCount { get; set; }
        [Description("Số đối tượng cọc cũ đã xóa.")] public int ErasedCount { get; set; }
        [Description("Số cọc không tạo được Sample Line (Civil 3D từ chối), lý do trong Notes.")] public int FailedCount { get; set; }
        public List<string> Notes { get; set; } = new List<string>();
    }

    [Description("Kết quả YT_GT_COC: từng tuyến đã rải.")]
    public sealed class StakeoutBatchResult
    {
        public List<StakeoutResult> Alignments { get; set; } = new List<StakeoutResult>();
        [Description("Tổng số cọc.")] public int StakeCount { get; set; }
        [Description("Tổng số Sample Line đã tạo.")] public int CreatedCount { get; set; }
        [Description("Tuyến bị bỏ (lỗi) và lý do.")] public List<string> Notes { get; set; } = new List<string>();
    }

    [Description("Một tuyến cần xuất bảng: tuyến, nhóm Sample Line chứa cọc đã chốt, trắc dọc thiết kế.")]
    public sealed class StakeExportTarget
    {
        [Description("Tên tuyến (Alignment).")] public string AlignmentName { get; set; } = string.Empty;
        [Description("Nhóm Sample Line chứa cọc. Bỏ trống = nhóm do YT_GT_COC tạo (\"<tuyến> - Cọc\"), không có thì nhóm đầu tiên.")]
        public string? SampleLineGroupName { get; set; }
        [Description("Trắc dọc thiết kế lấy cao độ TK. null = trắc dọc đã dùng khi rải cọc (ghi trong nhóm); chuỗi rỗng = không lấy.")]
        public string? ProfileName { get; set; }
    }

    [Description("Tham số YT_GT_BANGCOC: xuất bảng tọa độ cọc của các tuyến từ Sample Line đã chốt (kể cả cọc người dùng sửa, thêm tay).")]
    public sealed class StakeExportInput
    {
        [Description("Các tuyến cần xuất. Rỗng = mọi tuyến có nhóm Sample Line.")]
        public List<StakeExportTarget> Alignments { get; set; } = new List<StakeExportTarget>();
        [Description("Mặt tự nhiên (Surface) lấy cao độ TN tại cọc. Bỏ trống = không lấy.")] public string? SurfaceName { get; set; }
        [Description("Tệp .xlsx cần ghi: sheet TỔNG HỢP và mỗi tuyến một sheet. Bỏ trống = không ghi.")] public string? ExcelPath { get; set; }
    }

    [Description("Kết quả YT_GT_BANGCOC.")]
    public sealed class StakeExportResult
    {
        public List<StakeoutResult> Alignments { get; set; } = new List<StakeoutResult>();
        [Description("Tổng số cọc.")] public int StakeCount { get; set; }
        [Description("Tệp .xlsx đã ghi.")] public string ExcelPath { get; set; } = string.Empty;
        public List<string> Notes { get; set; } = new List<string>();
    }

    /// <summary>Sinh danh sách cọc theo lý trình (chưa có tọa độ). Thuần, kiểm thử được. HỢP ĐỒNG.</summary>
    public static class StakeoutBuilder
    {
        /// <summary>Các cọc cách nhau không quá giá trị này (m) coi là trùng.</summary>
        public const double MergeTolerance = 0.005;

        /// <summary>Số cọc tối đa (chống nhập khoảng cách quá nhỏ).</summary>
        public const int MaxStakes = 100000;

        /// <summary>
        /// Quy tắc: Km = bội 1000; H = bội 100 không phải bội 1000, tên H1..H9; cọc chủ yếu đường cong TĐn/NĐn/Pn/NCn/TCn theo số đỉnh;
        /// chi tiết = bội DetailInterval trên đoạn thẳng và bội CurveInterval trong (TĐ, TC), đánh số liên tục theo lý trình.
        /// Cọc trùng lý trình (≤ MergeTolerance) gộp: tên lấy loại ưu tiên nhất (StakeKind nhỏ nhất), tên còn lại vào Note
        /// (bỏ tên cọc chi tiết). Cọc ngoài [đầu, cuối] tuyến bị bỏ, có ghi chú.
        /// </summary>
        public static List<StakeRow> Build(double startStation, double endStation, IReadOnlyList<CurveGroup> curves,
                                           StakeoutInput options, List<string>? notes = null, IEnumerable<ExtraStake>? extras = null)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (!(endStation > startStation)) throw new ArgumentException("Lý trình cuối phải lớn hơn lý trình đầu.");
            curves ??= new List<CurveGroup>();
            notes ??= new List<string>();
            if (options.DetailInterval < 0) throw new ArgumentException("Khoảng cách cọc chi tiết không được âm.");
            double curveStep = options.CurveInterval ?? options.DetailInterval;
            if (curveStep < 0) throw new ArgumentException("Khoảng cách cọc trong cong không được âm.");

            var raw = new List<(double Sta, StakeKind Kind, string Name, string Note)>();
            void Add(double s, StakeKind k, string n) => AddNoted(s, k, n, string.Empty);
            void AddNoted(double s, StakeKind k, string n, string note)
            {
                if (s < startStation - MergeTolerance || s > endStation + MergeTolerance) return;
                raw.Add((Math.Min(Math.Max(s, startStation), endStation), k, n, note ?? string.Empty));
                if (raw.Count > MaxStakes) throw new ArgumentException("Quá " + MaxStakes + " cọc: tăng khoảng cách cọc.");
            }

            if (options.IncludeStartEnd)
            {
                Add(startStation, StakeKind.DauTuyen, "Đầu tuyến");
                Add(endStation, StakeKind.CuoiTuyen, "Cuối tuyến");
            }

            if (options.IncludeKm || options.IncludeH)
            {
                long first = (long)Math.Ceiling((startStation - MergeTolerance) / 100.0);
                long last = (long)Math.Floor((endStation + MergeTolerance) / 100.0);
                if (last - first > MaxStakes) throw new ArgumentException("Tuyến quá dài.");
                for (long i = first; i <= last; i++)
                {
                    // Lý trình âm đặt tên đối xứng như StationFormatter: −100 = "-Km0+100" → H1, −1000 → "-Km1"
                    long abs = Math.Abs(i), h = abs % 10, km = abs / 10;
                    string sign = i < 0 ? "-" : string.Empty;
                    if (h == 0 && options.IncludeKm) Add(i * 100.0, StakeKind.Km, sign + "Km" + km.ToString(CultureInfo.InvariantCulture));
                    else if (h != 0 && options.IncludeH) Add(i * 100.0, StakeKind.H, sign + "H" + h.ToString(CultureInfo.InvariantCulture));
                }
            }

            if (options.IncludeCurvePoints)
            {
                foreach (var c in curves)
                {
                    string n = c.Index.ToString(CultureInfo.InvariantCulture);
                    Add(c.StartStation, StakeKind.TiepDau, "TĐ" + n);
                    if (c.ArcStartStation.HasValue) Add(c.ArcStartStation.Value, StakeKind.NoiDau, "NĐ" + n);
                    Add(c.MidStation, StakeKind.GiuaCong, "P" + n);
                    if (c.ArcEndStation.HasValue) Add(c.ArcEndStation.Value, StakeKind.NoiCuoi, "NC" + n);
                    Add(c.EndStation, StakeKind.TiepCuoi, "TC" + n);
                }
            }

            foreach (var x in extras ?? options.ExtraStakes ?? new List<ExtraStake>())
            {
                if (x == null) continue;
                string name = string.IsNullOrWhiteSpace(x.Name) ? "Cọc bổ sung" : x.Name.Trim();
                if (x.Station < startStation - MergeTolerance || x.Station > endStation + MergeTolerance)
                    notes.Add("Bỏ cọc \"" + name + "\" lý trình " + StationFormatter.Format(x.Station) + ": ngoài phạm vi tuyến.");
                else AddNoted(x.Station, x.Kind ?? StakeKind.BoSung, name, x.Note ?? string.Empty);
            }

            // Cọc chi tiết: bội số khoảng cách, đánh số sau khi gộp
            bool InCurve(double s) => curves.Any(c => s > c.StartStation + MergeTolerance && s < c.EndStation - MergeTolerance);
            AddMultiples(startStation, endStation, options.DetailInterval, s => !InCurve(s), Add);
            AddMultiples(startStation, endStation, curveStep, InCurve, Add);

            // Gộp theo lý trình
            var sorted = raw.OrderBy(r => r.Sta).ThenBy(r => Rank(r.Kind)).ToList();
            var clusters = new List<List<(double Sta, StakeKind Kind, string Name, string Note)>>();
            foreach (var r in sorted)
            {
                if (clusters.Count > 0 && r.Sta - clusters[clusters.Count - 1][0].Sta <= MergeTolerance) clusters[clusters.Count - 1].Add(r);
                else clusters.Add(new List<(double, StakeKind, string, string)> { r });
            }

            var rows = new List<StakeRow>();
            int detailNo = 0;
            string prefix = options.DetailPrefix ?? string.Empty;
            foreach (var cl in clusters)
            {
                var best = cl.OrderBy(r => Rank(r.Kind)).First();
                string name = best.Name;
                if (best.Kind == StakeKind.ChiTiet)
                {
                    detailNo++;
                    name = prefix + detailNo.ToString(CultureInfo.InvariantCulture);
                }
                var others = cl.Where(r => r.Kind != StakeKind.ChiTiet && !(r.Kind == best.Kind && r.Name == best.Name))
                               .Select(r => r.Name).Concat(cl.Select(r => r.Note)).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
                // Lý trình đại diện: của cọc ưu tiên nhất (Km/H/đường cong chính xác hơn cọc chi tiết tính bằng phép nhân)
                rows.Add(new StakeRow { Name = name, Kind = best.Kind, Station = best.Sta, Note = string.Join(", ", others) });
            }

            double prev = startStation;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                r.No = i + 1;
                r.StationText = StationFormatter.Format(r.Station);
                r.Distance = i == 0 ? r.Station - startStation : r.Station - prev;
                r.Cumulative = r.Station - startStation;
                prev = r.Station;
            }
            return rows;
        }

        /// <summary>
        /// Cọc bổ sung của một tuyến: cọc ghi đúng tên tuyến; cọc không ghi tuyến chỉ nhận khi đang rải đúng một tuyến.
        /// </summary>
        public static List<ExtraStake> ExtrasFor(StakeoutInput input, string alignmentName)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            int targets = input.EffectiveTargets().Count;
            return (input.ExtraStakes ?? new List<ExtraStake>()).Where(x => x != null && (string.IsNullOrWhiteSpace(x.AlignmentName)
                ? targets <= 1
                : string.Equals(x.AlignmentName!.Trim(), alignmentName?.Trim(), StringComparison.OrdinalIgnoreCase))).ToList();
        }

        /// <summary>Ghi chú cọc bổ sung bị bỏ: không ghi tuyến khi rải nhiều tuyến, hoặc ghi tuyến không có trong danh sách rải.</summary>
        public static List<string> ExtraNotes(StakeoutInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var targets = new HashSet<string>(input.EffectiveTargets().Select(t => t.AlignmentName.Trim()), StringComparer.OrdinalIgnoreCase);
            var notes = new List<string>();
            var extras = (input.ExtraStakes ?? new List<ExtraStake>()).Where(x => x != null).ToList();
            int unnamed = targets.Count > 1 ? extras.Count(x => string.IsNullOrWhiteSpace(x.AlignmentName)) : 0;
            if (unnamed > 0) notes.Add(unnamed + " cọc bổ sung không ghi tuyến: bỏ vì đang rải " + targets.Count + " tuyến.");
            foreach (var x in extras.Where(x => !string.IsNullOrWhiteSpace(x.AlignmentName) && !targets.Contains(x.AlignmentName!.Trim())))
                notes.Add("Bỏ cọc bổ sung \"" + x.Name + "\": tuyến \"" + x.AlignmentName + "\" không nằm trong danh sách rải.");
            return notes;
        }

        /// <summary>
        /// Thứ tự ưu tiên đặt tên khi nhiều cọc trùng lý trình (nhỏ = ưu tiên): theo giá trị StakeKind, riêng cọc nút giao và
        /// bó vỉa xếp sau đầu/cuối tuyến (đầu tuyến nhánh ở nút chữ T giữ tên "Đầu tuyến", NG vào ghi chú), trước cọc chi tiết.
        /// </summary>
        public static int Rank(StakeKind k) => k == StakeKind.NutGiao || k == StakeKind.BoVia ? (2 * (int)StakeKind.CuoiTuyen) + 1 : 2 * (int)k;

        /// <summary>Đoán loại cọc từ tên (Sample Line do bản cũ tạo, XData chưa ghi loại).</summary>
        public static StakeKind GuessKind(string? name)
        {
            string n = (name ?? string.Empty).Trim();
            if (n.StartsWith("-", StringComparison.Ordinal)) n = n.Substring(1);
            bool Num(string prefix) => n.StartsWith(prefix, StringComparison.Ordinal) && n.Length > prefix.Length && char.IsDigit(n[prefix.Length]);
            if (Num("Km")) return StakeKind.Km;
            if (Num("H")) return StakeKind.H;
            if (Num("TĐ")) return StakeKind.TiepDau;
            if (Num("NĐ")) return StakeKind.NoiDau;
            if (Num("NC")) return StakeKind.NoiCuoi;
            if (Num("TC")) return StakeKind.TiepCuoi;
            if (Num("P")) return StakeKind.GiuaCong;
            if (Num("NG")) return StakeKind.NutGiao;
            if (Num("BV")) return StakeKind.BoVia;
            if (n == "Đầu tuyến") return StakeKind.DauTuyen;
            if (n == "Cuối tuyến") return StakeKind.CuoiTuyen;
            return StakeKind.ChiTiet;
        }

        /// <summary>
        /// Sắp cọc theo lý trình, đánh lại STT, lý trình dạng chữ, khoảng cách lẻ và cộng dồn từ <paramref name="startStation"/>
        /// (dùng khi đọc lại Sample Line đã chốt: người dùng có thể đã dời, thêm, xóa cọc).
        /// </summary>
        public static List<StakeRow> Renumber(IEnumerable<StakeRow> rows, double startStation)
        {
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            var list = rows.Where(r => r != null).OrderBy(r => r.Station).ThenBy(r => r.Kind).ToList();
            double prev = startStation;
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                r.No = i + 1;
                r.StationText = StationFormatter.Format(r.Station);
                r.Distance = r.Station - prev;
                r.Cumulative = r.Station - startStation;
                prev = r.Station;
            }
            return list;
        }

        private static void AddMultiples(double start, double end, double step, Func<double, bool> accept, Action<double, StakeKind, string> add)
        {
            if (!(step > 0)) return;
            if ((end - start) / step > MaxStakes) throw new ArgumentException("Quá " + MaxStakes + " cọc: tăng khoảng cách cọc.");
            long first = (long)Math.Ceiling((start - MergeTolerance) / step);
            long last = (long)Math.Floor((end + MergeTolerance) / step);
            for (long i = first; i <= last; i++)
            {
                double s = Math.Round(i * step, 6);
                if (accept(s)) add(s, StakeKind.ChiTiet, string.Empty);
            }
        }

        /// <summary>
        /// Gán <see cref="StakeRow.SampleLineName"/> duy nhất. Civil 3D không cho trùng tên Sample Line trong CẢ bản vẽ
        /// ("Sample line name should not duplicate", log 17/12: mọi tuyến đều có Km0, C1... nên tuyến thứ hai trở đi lỗi hết):
        /// <paramref name="existing"/> phải là tên Sample Line của mọi nhóm, mọi tuyến trong bản vẽ.
        /// Có <paramref name="alignmentName"/>: tên dạng "&lt;tuyến&gt; - &lt;cọc&gt;" (<paramref name="withAlignment"/> = true), hoặc chỉ tên cọc,
        /// trùng thì mới thêm tuyến (false). Tên trùng trong tuyến (H1 ở mỗi km) thêm hậu tố km "H1 (Km1)"; vẫn trùng thì "_2", "_3"...
        /// Tên cọc (cột bảng tọa độ) không đổi: chỉ tên đối tượng Sample Line.
        /// </summary>
        public static void AssignSampleLineNames(IList<StakeRow> rows, IEnumerable<string>? existing = null, string? alignmentName = null,
                                                 bool withAlignment = true)
        {
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            var used = new HashSet<string>(existing ?? new string[0], StringComparer.OrdinalIgnoreCase);
            var dup = new HashSet<string>(rows.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key),
                                          StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows)
            {
                string n = string.IsNullOrWhiteSpace(r.Name) ? "Cọc " + r.No.ToString(CultureInfo.InvariantCulture) : r.Name;
                if (dup.Contains(n) && r.Kind == StakeKind.H)
                {
                    long km = (long)Math.Floor(Math.Abs(r.Station) / 1000.0 + 1e-9);
                    n += " (" + (r.Station < 0 ? "-" : string.Empty) + "Km" + km.ToString(CultureInfo.InvariantCulture) + ")";
                }
                if (!string.IsNullOrWhiteSpace(alignmentName) && (withAlignment || used.Contains(n))) n = alignmentName!.Trim() + " - " + n;
                string candidate = n;
                for (int k = 2; used.Contains(candidate); k++) candidate = n + "_" + k.ToString(CultureInfo.InvariantCulture);
                used.Add(candidate);
                r.SampleLineName = candidate;
            }
        }

        public static string KindText(StakeKind k)
        {
            switch (k)
            {
                case StakeKind.Km: return "Cọc Km";
                case StakeKind.H: return "Cọc H";
                case StakeKind.TiepDau: return "Tiếp đầu";
                case StakeKind.NoiDau: return "Nối đầu";
                case StakeKind.GiuaCong: return "Giữa cong";
                case StakeKind.NoiCuoi: return "Nối cuối";
                case StakeKind.TiepCuoi: return "Tiếp cuối";
                case StakeKind.BoSung: return "Bổ sung";
                case StakeKind.DauTuyen: return "Đầu tuyến";
                case StakeKind.CuoiTuyen: return "Cuối tuyến";
                case StakeKind.SampleLine: return "Sample Line";
                case StakeKind.NutGiao: return "Nút giao";
                case StakeKind.BoVia: return "Bó vỉa";
                default: return "Chi tiết";
            }
        }
    }

    /// <summary>Bảng tọa độ cọc: tiêu đề cột, dòng hiển thị, sheet Excel.</summary>
    public static class StakeTable
    {
        public static readonly string[] Headers =
        {
            "STT", "Tên cọc", "Lý trình", "K.cách lẻ (m)", "K.cách cộng dồn (m)", "X (Bắc)", "Y (Đông)",
            "Cao độ TN (m)", "Cao độ TK (m)", "Đào(−)/Đắp(+) (m)", "Loại", "Ghi chú",
        };

        public static List<IReadOnlyList<string>> Rows(IEnumerable<StakeRow> stakes, IFormatProvider fmt)
        {
            string N(double? v, string f) => v.HasValue ? v.Value.ToString(f, fmt) : string.Empty;
            return stakes.Select(s => (IReadOnlyList<string>)new[]
            {
                s.No.ToString(fmt), s.Name, s.StationText, s.Distance.ToString("0.00", fmt), s.Cumulative.ToString("0.00", fmt),
                s.Northing.ToString("0.000", fmt), s.Easting.ToString("0.000", fmt), N(s.ExistingZ, "0.00"), N(s.DesignZ, "0.00"),
                s.Height.HasValue ? (s.Height.Value >= 0 ? "+" : string.Empty) + s.Height.Value.ToString("0.00", fmt) : string.Empty,
                StakeoutBuilder.KindText(s.Kind), s.Note,
            }).ToList();
        }

        public static XlsxWorkbook ToWorkbook(StakeoutResult res)
        {
            if (res == null) throw new ArgumentNullException(nameof(res));
            var wb = new XlsxWorkbook();
            AddSheet(wb, res);
            return wb;
        }

        /// <summary>Tiêu đề cột sheet TỔNG HỢP.</summary>
        public static readonly string[] SummaryHeaders =
        {
            "STT", "Tuyến", "Nhóm Sample Line", "Trắc dọc TK", "Lý trình đầu", "Lý trình cuối", "Chiều dài (m)", "Số cọc", "Ghi chú",
        };

        /// <summary>Nhiều tuyến: sheet TỔNG HỢP (một dòng mỗi tuyến, dòng TỔNG) rồi mỗi tuyến một sheet.</summary>
        public static XlsxWorkbook ToWorkbook(IEnumerable<StakeoutResult> alignments)
        {
            if (alignments == null) throw new ArgumentNullException(nameof(alignments));
            var list = alignments.Where(a => a != null).ToList();
            var wb = new XlsxWorkbook();
            var sum = wb.AddSheet("TONG HOP");
            sum.TitleLines.Add("BẢNG TỔNG HỢP CỌC CÁC TUYẾN");
            sum.TitleLines.Add(list.Count + " tuyến. Chi tiết tọa độ, cao độ mỗi tuyến ở sheet cùng tên.");
            sum.Headers.AddRange(SummaryHeaders);
            sum.ColumnFormats[6] = "0.00";
            sum.ColumnWidths[0] = 6;
            sum.ColumnWidths[1] = 22;
            sum.ColumnWidths[2] = 22;
            sum.ColumnWidths[3] = 16;
            sum.ColumnWidths[4] = 14;
            sum.ColumnWidths[5] = 14;
            sum.ColumnWidths[8] = 30;
            int no = 0;
            foreach (var a in list)
                sum.AddRow(++no, a.AlignmentName, a.SampleLineGroupName, a.ProfileName, StationFormatter.Format(a.StartStation),
                           StationFormatter.Format(a.EndStation), a.EndStation - a.StartStation, a.Stakes.Count, string.Join("; ", a.Notes));
            sum.AddRow(null, "TỔNG", null, null, null, null, list.Sum(a => a.EndStation - a.StartStation), list.Sum(a => a.Stakes.Count)).Bold = true;
            foreach (var a in list) AddSheet(wb, a);
            return wb;
        }

        private static void AddSheet(XlsxWorkbook wb, StakeoutResult res)
        {
            var sh = wb.AddSheet(string.IsNullOrWhiteSpace(res.AlignmentName) ? "Toa do coc" : res.AlignmentName);
            sh.TitleLines.Add("BẢNG TỌA ĐỘ CỌC: " + res.AlignmentName);
            sh.TitleLines.Add("Lý trình " + StationFormatter.Format(res.StartStation) + " – " + StationFormatter.Format(res.EndStation)
                              + ". Tọa độ X hướng Bắc, Y hướng Đông. Đào(−)/Đắp(+) = cao độ TK − TN.");
            sh.Headers.AddRange(Headers);
            sh.ColumnFormats[3] = "0.00";
            sh.ColumnFormats[4] = "0.00";
            sh.ColumnFormats[5] = "0.000";
            sh.ColumnFormats[6] = "0.000";
            sh.ColumnFormats[7] = "0.00";
            sh.ColumnFormats[8] = "0.00";
            sh.ColumnFormats[9] = "+0.00;-0.00;0.00";
            sh.ColumnWidths[0] = 6;
            sh.ColumnWidths[1] = 12;
            sh.ColumnWidths[2] = 14;
            sh.ColumnWidths[5] = 15;
            sh.ColumnWidths[6] = 15;
            sh.ColumnWidths[11] = 24;
            foreach (var s in res.Stakes)
                sh.AddRow(s.No, s.Name, s.StationText, s.Distance, s.Cumulative, s.Northing, s.Easting, s.ExistingZ, s.DesignZ, s.Height,
                          StakeoutBuilder.KindText(s.Kind), s.Note);
        }
    }
}
