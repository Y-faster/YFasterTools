using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace YFaster.Core.KhaoSat
{
    /// <summary>Một chữ (TEXT/MTEXT) đọc từ bản vẽ: nội dung, vị trí, layer.</summary>
    public sealed class TextSample
    {
        public string Text { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        [Description("Z của điểm chèn chữ (nhiều bản vẽ đặt Z = cao độ).")] public double Z { get; set; }
        public string Layer { get; set; } = string.Empty;
        public string Handle { get; set; } = string.Empty;
    }

    [Description("Kết quả chuyển chữ cao độ thành điểm.")]
    public sealed class TextElevationResult
    {
        public List<SurveyPoint> Points { get; set; } = new List<SurveyPoint>();
        [Description("Số chữ không đọc được thành số (bỏ qua).")] public int NonNumeric { get; set; }
        [Description("Số chữ có Z điểm chèn khác giá trị chữ (> 0,01 m, Z ≠ 0): lấy theo giá trị chữ.")] public int ZMismatch { get; set; }
        public List<string> Notes { get; set; } = new List<string>();
    }

    /// <summary>
    /// Chuyển chữ cao độ trong bản vẽ (ghi cao độ điểm đo, nhãn đường đồng mức đã phá khối...) thành điểm đo.
    /// Vị trí = điểm chèn chữ (TEXT căn lề khác trái dưới: điểm căn; MTEXT: Location), cao độ = số trong chữ.
    /// </summary>
    public static class TextElevation
    {
        private static readonly Regex MTextFormat = new Regex(@"\\[A-Za-z][^;\\{}]*;|\\[PpNnLlOoKkXx~]|[{}]", RegexOptions.Compiled);
        private static readonly Regex Elevation = new Regex(
            @"^\s*(?:(?:Z|H|CĐ|CD|CAO\s*ĐỘ|CAO\s*DO)\s*[=:]?\s*)?([-+]?\d+(?:[.,]\d+)?)\s*(?:m)?\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// Lấy cao độ từ nội dung chữ: bỏ mã định dạng MTEXT ({\fArial|b0;...}, \P...); chấp nhận tiền tố "Z", "H", "CĐ",
        /// "Cao độ" (có thể kèm = hoặc :), dấu +, hậu tố "m", dấu phẩy thập phân. Chữ khác (ví dụ "D300", "i=2%", "Km1+200") → false.
        /// </summary>
        public static bool TryParse(string? raw, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = MTextFormat.Replace(raw!, " ").Replace("%%p", " ").Replace("%%P", " ");
            var m = Elevation.Match(s);
            if (!m.Success) return false;
            return double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        public static TextElevationResult ToPoints(IEnumerable<TextSample> texts, IEnumerable<string>? layers)
        {
            if (texts == null) throw new ArgumentNullException(nameof(texts));
            var accept = new HashSet<string>((layers ?? Enumerable.Empty<string>()).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()),
                                             StringComparer.OrdinalIgnoreCase);
            var res = new TextElevationResult();
            int n = 0;
            foreach (var t in texts)
            {
                if (t == null) continue;
                if (accept.Count > 0 && !accept.Contains(t.Layer ?? string.Empty)) continue;
                if (!TryParse(t.Text, out double z)) { res.NonNumeric++; continue; }
                if (Math.Abs(t.Z) > 1e-9 && Math.Abs(t.Z - z) > 0.01) res.ZMismatch++;
                res.Points.Add(new SurveyPoint
                {
                    Name = "C" + (++n).ToString(CultureInfo.InvariantCulture),
                    Easting = t.X,
                    Northing = t.Y,
                    Elevation = z,
                    Description = t.Layer ?? string.Empty,
                });
            }
            if (res.NonNumeric > 0) res.Notes.Add(res.NonNumeric + " chữ không phải cao độ (không đúng một số) bị bỏ qua.");
            if (res.ZMismatch > 0) res.Notes.Add(res.ZMismatch + " chữ có Z điểm chèn khác giá trị ghi: dùng giá trị ghi trên chữ.");
            if (res.Points.Count > 0 && res.Points.All(p => p.Description.IndexOf("TOPO", StringComparison.OrdinalIgnoreCase) >= 0))
                res.Notes.Add("Chữ nằm trên layer đường đồng mức (C-TOPO-*): đây là nhãn đồng mức, điểm chỉ phân bố dọc đường đồng mức. "
                              + "Nếu còn đường đồng mức (polyline có cao độ), dựng mặt từ đường đồng mức sẽ đủ dữ liệu hơn.");
            return res;
        }
    }
}
