using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace YFaster.Core.ThoatNuoc
{
    [Description("Một mẫu cao độ mặt đất dọc cống.")]
    public sealed class TnGroundSample
    {
        [Description("Khoảng cách bằng tính từ đầu Start của thân cống (m).")] public double Distance { get; set; }
        [Description("Cao độ mặt đất (m); null = không lấy được (ngoài mặt).")] public double? Z { get; set; }
    }

    [Description("Dữ liệu một cống (Pipe) đọc từ Civil 3D. Z là cao độ TÂM ống.")]
    public sealed class TnPipe
    {
        public string Handle { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Network { get; set; } = string.Empty;
        [Description("Tên cỡ (PartSizeName), ví dụ \"D300 BTCT\".")] public string SizeName { get; set; } = string.Empty;
        public string Material { get; set; } = string.Empty;
        [Description("Hình dạng mặt cắt (Circular, Rectangular...).")] public string Shape { get; set; } = string.Empty;
        [Description("Đường kính hoặc bề rộng trong (m).")] public double InnerDiameter { get; set; }
        [Description("Chiều cao trong (m); ống tròn = đường kính trong.")] public double InnerHeight { get; set; }
        [Description("Đường kính hoặc bề rộng ngoài (m).")] public double OuterDiameter { get; set; }
        [Description("Chiều cao ngoài (m).")] public double OuterHeight { get; set; }
        [Description("Chiều dày thành ống (m).")] public double WallThickness { get; set; }
        public double StartX { get; set; }
        public double StartY { get; set; }
        [Description("Cao độ tâm ống tại đầu Start (m).")] public double StartZ { get; set; }
        public double EndX { get; set; }
        public double EndY { get; set; }
        [Description("Cao độ tâm ống tại đầu End (m).")] public double EndZ { get; set; }
        [Description("Chiều dài bằng tâm giếng – tâm giếng (m); 0 = không có, dùng chiều dài thân.")] public double CenterToCenterLength { get; set; }
        [Description("Tên giếng ở đầu Start; rỗng = không nối.")] public string StartStructure { get; set; } = string.Empty;
        [Description("Tên giếng ở đầu End; rỗng = không nối.")] public string EndStructure { get; set; } = string.Empty;
        [Description("FlowDirectionMethod của Civil 3D: StartToEnd, EndToStart, BySlope, BiDirectional.")] public string FlowMethod { get; set; } = "BySlope";
        [Description("Minimum Cover do Civil 3D tính (đỉnh ngoài ống tới Reference Surface, nhỏ nhất dọc cống, m); null = cống chưa gán mặt hoặc không đọc được.")]
        public double? C3dMinCover { get; set; }
        [Description("Tên Reference Surface của cống trong Civil 3D; rỗng = chưa gán.")] public string C3dReferenceSurface { get; set; } = string.Empty;
        [Description("Độ sâu chôn nhỏ nhất do tool tính trên chính Reference Surface của cống (lấy mẫu 1 m), để so cùng mặt với Civil 3D (m).")]
        public double? RefMinCover { get; set; }
        [Description("Tên Style của cống trong Civil 3D.")] public string StyleName { get; set; } = string.Empty;
        [Description("Cao độ mặt đất dọc cống (nếu đã lấy mẫu trên mặt).")] public List<TnGroundSample> Ground { get; set; } = new List<TnGroundSample>();

        /// <summary>Chiều dài bằng của thân cống (giữa hai đầu Start/End).</summary>
        public double Length2D => Math.Sqrt(((EndX - StartX) * (EndX - StartX)) + ((EndY - StartY) * (EndY - StartY)));
        public double StartInvert => StartZ - (InnerHeight / 2);
        public double EndInvert => EndZ - (InnerHeight / 2);
        public double StartOuterCrown => StartZ + (OuterHeight / 2);
        public double EndOuterCrown => EndZ + (OuterHeight / 2);
        /// <summary>Đường kính trong làm tròn mm.</summary>
        public int DiameterMm => (int)Math.Round(InnerDiameter * 1000, MidpointRounding.AwayFromZero);
    }

    [Description("Dữ liệu một giếng/hố ga (Structure) đọc từ Civil 3D.")]
    public sealed class TnStructure
    {
        public string Handle { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Network { get; set; } = string.Empty;
        [Description("Tên cỡ/loại (PartSizeName).")] public string SizeName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        [Description("Tọa độ bản vẽ x (Đông).")] public double X { get; set; }
        [Description("Tọa độ bản vẽ y (Bắc).")] public double Y { get; set; }
        [Description("Cao độ nắp (m); null = không có.")] public double? RimElevation { get; set; }
        [Description("Cao độ đáy giếng (m); null = không có.")] public double? SumpElevation { get; set; }
        [Description("Null Structure (điểm nối không có giếng thật).")] public bool IsNullStructure { get; set; }
        [Description("Tên Style của giếng trong Civil 3D.")] public string StyleName { get; set; } = string.Empty;
        [Description("Giếng đã được YT_TN_GIENG đánh số ở lần áp dụng trước (đánh dấu XData trong bản vẽ).")] public bool Numbered { get; set; }
        [Description("Cao độ mặt đất chọn cho lần chạy (mặt tự nhiên) tại tâm giếng (m); null = không chọn mặt hoặc ngoài mặt.")]
        public double? GroundElevation { get; set; }
    }

    /// <summary>Chiều dòng chảy của cống theo dữ liệu Civil 3D.</summary>
    public enum TnFlow
    {
        /// <summary>Start là thượng lưu.</summary>
        XuoiStartEnd = 0,
        /// <summary>End là thượng lưu.</summary>
        NguocEndStart = 1,
        /// <summary>Không xác định (hai đầu bằng nhau với BySlope, hoặc BiDirectional).</summary>
        KhongXacDinh = 2,
    }

    /// <summary>Phép tính hình học/thủy lực đơn giản dùng chung cho các lệnh Thoát nước.</summary>
    public static class TnPipeMath
    {
        /// <summary>
        /// Chiều dòng chảy: StartToEnd/EndToStart theo khai báo; BySlope (và giá trị lạ) theo đáy cao hơn là thượng lưu;
        /// BiDirectional → theo dốc nhưng <paramref name="declared"/> = false.
        /// </summary>
        public static TnFlow Flow(TnPipe p, out bool declared)
        {
            string m = (p.FlowMethod ?? string.Empty).Trim();
            declared = false;
            if (m.Equals("StartToEnd", StringComparison.OrdinalIgnoreCase)) { declared = true; return TnFlow.XuoiStartEnd; }
            if (m.Equals("EndToStart", StringComparison.OrdinalIgnoreCase)) { declared = true; return TnFlow.NguocEndStart; }
            double d = p.StartInvert - p.EndInvert;
            if (Math.Abs(d) < 1e-9) return TnFlow.KhongXacDinh;
            return d > 0 ? TnFlow.XuoiStartEnd : TnFlow.NguocEndStart;
        }

        public static bool IsBidirectional(TnPipe p) =>
            (p.FlowMethod ?? string.Empty).Trim().Equals("BiDirectional", StringComparison.OrdinalIgnoreCase);

        /// <summary>Độ dốc ‰ theo chiều chảy (dương = xuôi). Chiều không xác định → theo Start→End.</summary>
        public static double SlopePermille(TnPipe p)
        {
            double l = p.Length2D;
            if (l < 1e-9) return 0;
            var f = Flow(p, out _);
            double up = f == TnFlow.NguocEndStart ? p.EndInvert : p.StartInvert;
            double down = f == TnFlow.NguocEndStart ? p.StartInvert : p.EndInvert;
            return (up - down) / l * 1000.0;
        }

        /// <summary>Tên giếng thượng lưu/hạ lưu theo chiều chảy (không xác định → Start/End).</summary>
        public static (string Up, string Down) UpDown(TnPipe p)
            => Flow(p, out _) == TnFlow.NguocEndStart ? (p.EndStructure, p.StartStructure) : (p.StartStructure, p.EndStructure);

        /// <summary>Đáy trong tại đầu nối với giếng <paramref name="structure"/> (null nếu không nối).</summary>
        public static double? InvertAt(TnPipe p, string structure)
        {
            if (Same(p.StartStructure, structure)) return p.StartInvert;
            if (Same(p.EndStructure, structure)) return p.EndInvert;
            return null;
        }

        /// <summary>
        /// Cao độ đất dọc cống, đã sắp theo khoảng cách: dùng <see cref="TnPipe.Ground"/> nếu có; không thì cao độ nắp
        /// giếng hai đầu (nếu có; Null Structure không có nắp thật nên coi như thiếu). Mẫu không có Z vẫn giữ (Z = null).
        /// </summary>
        public static List<TnGroundSample> GroundProfile(TnPipe p, IDictionary<string, TnStructure>? structures)
        {
            if (p.Ground != null && p.Ground.Count > 0)
                return p.Ground.Where(g => g != null).OrderBy(g => g.Distance).ToList();
            double? zs = null, ze = null;
            if (structures != null)
            {
                if (!string.IsNullOrEmpty(p.StartStructure) && structures.TryGetValue(p.StartStructure, out var s) && !s.IsNullStructure) zs = s.RimElevation;
                if (!string.IsNullOrEmpty(p.EndStructure) && structures.TryGetValue(p.EndStructure, out var e) && !e.IsNullStructure) ze = e.RimElevation;
            }
            return new List<TnGroundSample>
            {
                new TnGroundSample { Distance = 0, Z = zs },
                new TnGroundSample { Distance = p.Length2D, Z = ze },
            };
        }

        /// <summary>Nội suy tuyến tính giá trị a (tại 0) → b (tại L) ở khoảng cách s.</summary>
        public static double Lerp(double a, double b, double s, double length)
            => length < 1e-9 ? a : a + ((b - a) * Math.Max(0, Math.Min(1, s / length)));

        /// <summary>Khoảng cách lấy mẫu dọc cống: 0, step, 2·step..., L (luôn có hai đầu).</summary>
        /// <summary>
        /// Độ sâu chôn nhỏ nhất dọc cống = Z đất − Z đỉnh ngoài ống (đỉnh nội suy thẳng giữa hai đầu), cùng định nghĩa với
        /// Minimum Cover của Civil 3D. Null khi không điểm nào có cao độ đất. <paramref name="station"/>: khoảng cách từ đầu Start.
        /// </summary>
        public static double? MinCover(TnPipe p, IDictionary<string, TnStructure>? structures, out double station, out int missing, out int samples)
        {
            var ground = GroundProfile(p, structures);
            double L = p.Length2D;
            double? worst = null;
            station = 0;
            missing = 0;
            samples = ground.Count;
            foreach (var g in ground)
            {
                if (!g.Z.HasValue) { missing++; continue; }
                double cover = g.Z.Value - Lerp(p.StartOuterCrown, p.EndOuterCrown, g.Distance, L);
                if (!worst.HasValue || cover < worst.Value) { worst = cover; station = g.Distance; }
            }
            return worst;
        }

        /// <summary>
        /// Ghi chú khi mặt đất của lần chạy khác Reference Surface của cống trong Civil 3D (khi đó hai độ sâu chôn không so trực tiếp được).
        /// <paramref name="surfaceName"/> null = lấy cao độ nắp giếng. Null = không có gì cần ghi.
        /// </summary>
        public static string? CoverSourceNote(IEnumerable<TnPipe> pipes, string? surfaceName)
        {
            var list = pipes.Where(p => p != null).ToList();
            int noRef = list.Count(p => string.IsNullOrEmpty(p.C3dReferenceSurface));
            int other = list.Count(p => !string.IsNullOrEmpty(p.C3dReferenceSurface)
                                        && !string.Equals(p.C3dReferenceSurface, surfaceName, StringComparison.OrdinalIgnoreCase));
            var parts = new List<string>();
            if (other > 0)
                parts.Add(other + " cống có Reference Surface trong Civil 3D khác " + (string.IsNullOrEmpty(surfaceName) ? "nguồn cao độ đất đã chọn (nắp giếng)" : "mặt \"" + surfaceName + "\"")
                          + ": độ sâu chôn của tool và Minimum Cover của Civil 3D tính theo hai mặt khác nhau");
            if (noRef > 0) parts.Add(noRef + " cống chưa gán Reference Surface nên không có Minimum Cover của Civil 3D để so");
            return parts.Count == 0 ? null : string.Join("; ", parts) + ".";
        }

        public static List<double> SampleStations(double length, double step)
        {
            var list = new List<double> { 0 };
            if (length <= 1e-9) return list;
            if (step > 1e-6)
            {
                int n = (int)Math.Floor(length / step);
                if (n > 10000) n = 10000; // chặn bước quá nhỏ
                double st = n == 10000 ? length / n : step;
                for (int i = 1; i <= n; i++)
                {
                    double s = i * st;
                    if (s < length - 1e-6) list.Add(s);
                }
            }
            list.Add(length);
            return list;
        }

        /// <summary>Từ điển giếng theo tên (không phân biệt hoa thường), theo một mạng.</summary>
        public static Dictionary<string, TnStructure> StructureMap(IEnumerable<TnStructure> structures)
        {
            var map = new Dictionary<string, TnStructure>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in structures)
                if (s != null && !string.IsNullOrEmpty(s.Name) && !map.ContainsKey(s.Name)) map[s.Name] = s;
            return map;
        }

        public static bool Same(string? a, string? b) =>
            !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
