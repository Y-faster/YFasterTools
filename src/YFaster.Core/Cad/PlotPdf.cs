using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YFaster.Core.Cad
{
    /// <summary>Nguồn tờ in của YT_IN_PDF.</summary>
    public enum PlotSource
    {
        [Description("Layout giấy (dùng thiết lập trang của layout)")]
        Layouts = 0,
        [Description("Theo khung tên: mỗi block/XREF khung tên trong Model và các layout là một tờ")]
        ModelFrames = 1,
    }

    [Description("Tham số in PDF hàng loạt (YT_IN_PDF).")]
    public sealed class PlotPdfInput
    {
        public PlotSource Source { get; set; } = PlotSource.Layouts;
        [Description("Source = Layouts: tên các layout cần in, theo thứ tự in. Rỗng = mọi layout giấy theo thứ tự tab.")]
        public List<string> Layouts { get; set; } = new List<string>();
        [Description("Source = ModelFrames: handle các block khung tên, theo thứ tự in. Rỗng = tìm theo FrameBlockFilter và sắp theo Order.")]
        public List<string> FrameHandles { get; set; } = new List<string>();
        [Description("Source = ModelFrames: mẫu tên block khung tên (* ?, ngăn bằng dấu phẩy). Rỗng = theo cài đặt YT_CAIDAT.")]
        public string FrameBlockFilter { get; set; } = string.Empty;
        [Description("Thứ tự khung tên trong mỗi không gian (Model, từng layout) khi FrameHandles rỗng.")]
        public SheetOrder Order { get; set; } = SheetOrder.Rows;
        [Description("Máy in PDF (.pc3). Rỗng = theo cài đặt (mặc định \"DWG To PDF.pc3\").")]
        public string Device { get; set; } = string.Empty;
        [Description("Bảng nét in .ctb/.stb. Rỗng = theo cài đặt (mặc định \"monochrome.ctb\").")]
        public string StyleSheet { get; set; } = string.Empty;
        [Description("Khổ giấy dùng khi không tự khớp được: tên ngắn (A0..A4) hoặc tên chuẩn của máy in. Rỗng = theo cài đặt.")]
        public string DefaultMedia { get; set; } = string.Empty;
        [Description("Thư mục ghi PDF. Rỗng = theo cài đặt, cài đặt rỗng = thư mục bản vẽ.")]
        public string OutputFolder { get; set; } = string.Empty;
        [Description("Mẫu tên tệp: {BanVe}, {Layout}, {STT}, {TT:THE}. Rỗng = theo cài đặt.")]
        public string FileNamePattern { get; set; } = string.Empty;
        [Description("true = gộp mọi tờ vào 1 tệp PDF nhiều trang; false = mỗi tờ một tệp. Null = theo cài đặt.")]
        public bool? CombineToOneFile { get; set; }
    }

    [Description("Kết quả in một tờ.")]
    public sealed class PlotSheetResult
    {
        [Description("Tên tờ: tên layout hoặc \"Model #n\".")]
        public string Name { get; set; } = string.Empty;
        [Description("Khổ giấy đã dùng (tên chuẩn của máy in).")]
        public string Media { get; set; } = string.Empty;
        [Description("Khổ giấy được tự khớp theo kích thước khung (false = dùng khổ mặc định/của layout).")]
        public bool MediaMatched { get; set; }
        public string File { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    [Description("Kết quả in PDF hàng loạt.")]
    public sealed class PlotPdfResult
    {
        [Description("Các tệp PDF đã ghi.")]
        public List<string> Files { get; set; } = new List<string>();
        public List<PlotSheetResult> Sheets { get; set; } = new List<PlotSheetResult>();
        public int Plotted { get; set; }
        public int Failed { get; set; }
    }

    /// <summary>Một tờ dự kiến in (hiển thị trong form YT_IN_PDF trước khi in).</summary>
    public sealed class PlotSheetInfo
    {
        [Description("Khóa: tên layout (Source = Layouts) hoặc handle khung tên (Source = ModelFrames).")]
        public string Key { get; set; } = string.Empty;
        [Description("Tên hiển thị: tên layout hoặc \"Model #n (tên block)\".")]
        public string Name { get; set; } = string.Empty;
        [Description("Tên layout dùng cho biến {Layout} trong mẫu tên tệp.")]
        public string LayoutName { get; set; } = string.Empty;
        [Description("Khổ giấy dự kiến (tên chuẩn của máy in).")]
        public string Media { get; set; } = string.Empty;
        public bool MediaMatched { get; set; }
        [Description("Xoay giấy 90°.")]
        public bool Rotate { get; set; }
        [Description("Ghi chú: cảnh báo khung xoay, không khớp khổ...")]
        public string Note { get; set; } = string.Empty;
        [Description("Thuộc tính khung tên (cho biến {TT:THE}).")]
        public List<AttributeValue> Attributes { get; set; } = new List<AttributeValue>();
    }

    /// <summary>Một khổ giấy của máy in: tên chuẩn (canonical) và kích thước giấy theo mm.</summary>
    public sealed class MediaInfo
    {
        public MediaInfo(string canonicalName, double widthMm, double heightMm)
        {
            CanonicalName = canonicalName;
            WidthMm = widthMm;
            HeightMm = heightMm;
        }

        public string CanonicalName { get; }
        public double WidthMm { get; }
        public double HeightMm { get; }
        public bool FullBleed => CanonicalName.IndexOf("full_bleed", StringComparison.OrdinalIgnoreCase) >= 0;
        public bool Landscape => WidthMm >= HeightMm;

        private static readonly Regex SizeRx = new Regex(@"\(([\d.]+)_x_([\d.]+)_(MM|Inches)\)",
                                                         RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Đọc kích thước từ tên chuẩn kiểu "ISO_full_bleed_A3_(420.00_x_297.00_MM)". Không đọc được → null.</summary>
        public static MediaInfo? Parse(string? canonicalName)
        {
            if (string.IsNullOrWhiteSpace(canonicalName)) return null;
            var m = SizeRx.Match(canonicalName);
            if (!m.Success) return null;
            if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double w)
                || !double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double h)
                || w <= 0 || h <= 0) return null;
            double k = string.Equals(m.Groups[3].Value, "Inches", StringComparison.OrdinalIgnoreCase) ? 25.4 : 1.0;
            return new MediaInfo(canonicalName!, w * k, h * k);
        }

        public override string ToString() => CanonicalName;
    }

    /// <summary>Kết quả khớp khổ giấy.</summary>
    public sealed class MediaMatch
    {
        public MediaMatch(MediaInfo media, bool rotate, double error)
        {
            Media = media;
            Rotate = rotate;
            Error = error;
        }

        public MediaInfo Media { get; }
        /// <summary>Cần xoay 90° (khung nằm ngang mà khổ giấy định nghĩa đứng, hoặc ngược lại).</summary>
        public bool Rotate { get; }
        /// <summary>Sai lệch tương đối lớn nhất của 2 cạnh (0,02 = 2 %).</summary>
        public double Error { get; }
    }

    /// <summary>Chọn khổ giấy của máy in PDF theo kích thước khung tên.</summary>
    public static class PaperMatcher
    {
        /// <summary>Sai lệch cho phép mặc định: 5 %.</summary>
        public const double DefaultTolerance = 0.05;

        /// <summary>
        /// Tìm khổ có kích thước gần nhất với khung (rộng × cao, đơn vị bản vẽ của định nghĩa block).
        /// Thử khung theo mm, rồi theo mét (×1000). Ưu tiên khổ full_bleed (không lề) khi sai lệch như nhau.
        /// Không khổ nào trong dung sai → null.
        /// </summary>
        public static MediaMatch? Match(double frameWidth, double frameHeight, IEnumerable<string> canonicalMediaNames,
                                        double tolerance = DefaultTolerance)
        {
            if (frameWidth <= 0 || frameHeight <= 0 || canonicalMediaNames == null) return null;
            var medias = canonicalMediaNames.Select(MediaInfo.Parse).Where(m => m != null).Select(m => m!).ToList();
            if (medias.Count == 0) return null;

            MediaMatch? best = null;
            foreach (double k in new[] { 1.0, 1000.0 })
            {
                double fl = Math.Max(frameWidth, frameHeight) * k, fs = Math.Min(frameWidth, frameHeight) * k;
                bool frameLandscape = frameWidth >= frameHeight;
                foreach (var m in medias)
                {
                    double ml = Math.Max(m.WidthMm, m.HeightMm), ms = Math.Min(m.WidthMm, m.HeightMm);
                    double err = Math.Max(Math.Abs(fl - ml) / ml, Math.Abs(fs - ms) / ms);
                    if (err > tolerance) continue;
                    // Khung gần vuông: không cần xoay
                    bool rotate = Math.Abs(fl - fs) > 1e-9 && frameLandscape != m.Landscape;
                    var cand = new MediaMatch(m, rotate, err);
                    if (best == null || Better(cand, best)) best = cand;
                }
                if (best != null) return best;
            }
            return null;
        }

        private static bool Better(MediaMatch a, MediaMatch b)
        {
            if (Math.Abs(a.Error - b.Error) > 1e-6) return a.Error < b.Error;
            if (a.Media.FullBleed != b.Media.FullBleed) return a.Media.FullBleed;
            if (a.Rotate != b.Rotate) return !a.Rotate;
            return false;
        }

        /// <summary>
        /// Tìm khổ theo tên: đúng tên chuẩn, hoặc tên ngắn "A3" (khớp "_A3_" trong tên chuẩn; ưu tiên full_bleed, khổ ngang).
        /// Không có → null.
        /// </summary>
        public static string? FindByName(IEnumerable<string> canonicalMediaNames, string? name)
        {
            if (canonicalMediaNames == null || string.IsNullOrWhiteSpace(name)) return null;
            var list = canonicalMediaNames.Where(n => !string.IsNullOrEmpty(n)).ToList();
            string want = name!.Trim();
            var exact = list.FirstOrDefault(n => string.Equals(n, want, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;

            string token = "_" + want + "_";
            return list
                .Where(n => n.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0
                         || n.StartsWith(want + "_", StringComparison.OrdinalIgnoreCase))
                .Select(n => new { Name = n, Info = MediaInfo.Parse(n) })
                .OrderByDescending(x => x.Info?.FullBleed ?? false)
                .ThenByDescending(x => x.Info?.Landscape ?? false)
                .ThenBy(x => x.Name.Length)
                .Select(x => x.Name)
                .FirstOrDefault();
        }

        /// <summary>Tên gọn để hiển thị: "A3 ngang (420 × 297 mm, không lề)".</summary>
        public static string Describe(string? canonicalName)
        {
            var m = MediaInfo.Parse(canonicalName);
            if (m == null) return canonicalName ?? string.Empty;
            var iso = Regex.Match(m.CanonicalName, @"_(A\d|B\d|C\d)_", RegexOptions.IgnoreCase);
            string size = iso.Success ? iso.Groups[1].Value.ToUpperInvariant() + " " : string.Empty;
            return size + (m.Landscape ? "ngang" : "đứng") + " ("
                   + m.WidthMm.ToString("0.#", CultureInfo.InvariantCulture) + " × "
                   + m.HeightMm.ToString("0.#", CultureInfo.InvariantCulture) + " mm"
                   + (m.FullBleed ? ", không lề" : string.Empty) + ")";
        }
    }

    /// <summary>Mẫu tên tệp PDF: {BanVe}, {Layout}, {STT}, {TT:THE}.</summary>
    public static class FileNamePattern
    {
        public const string Default = "{BanVe}_{Layout}";

        private static readonly Regex TokenRx = new Regex(@"\{([^{}]+)\}", RegexOptions.CultureInvariant);
        private static readonly char[] Invalid = "\\/:*?\"<>|".ToCharArray();

        /// <summary>
        /// Thay biến trong mẫu. <paramref name="number"/> là số thứ tự tờ (từ 1), đệm số 0 theo số chữ số của <paramref name="count"/>.
        /// Biến {TT:THE} lấy từ <paramref name="attributes"/> (không phân biệt hoa thường); thiếu → rỗng. Biến lạ giữ nguyên chữ.
        /// Kết quả đã bỏ ký tự cấm trong tên tệp Windows; rỗng → "BanIn".
        /// </summary>
        public static string Format(string? pattern, string drawingName, string layoutName, int number, int count,
                                    IEnumerable<AttributeValue>? attributes = null)
        {
            string p = string.IsNullOrWhiteSpace(pattern) ? Default : pattern!;
            int digits = Math.Max(2, Math.Max(1, count).ToString(CultureInfo.InvariantCulture).Length);
            var attrs = (attributes ?? Enumerable.Empty<AttributeValue>()).ToList();

            string s = TokenRx.Replace(p, m =>
            {
                string key = m.Groups[1].Value.Trim();
                if (key.Equals("BanVe", StringComparison.OrdinalIgnoreCase)) return drawingName ?? string.Empty;
                if (key.Equals("Layout", StringComparison.OrdinalIgnoreCase)) return layoutName ?? string.Empty;
                if (key.Equals("STT", StringComparison.OrdinalIgnoreCase))
                    return number.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0');
                if (key.StartsWith("TT:", StringComparison.OrdinalIgnoreCase))
                {
                    string tag = key.Substring(3).Trim();
                    return attrs.FirstOrDefault(a => string.Equals(a.Tag, tag, StringComparison.OrdinalIgnoreCase))?.Value ?? string.Empty;
                }
                return m.Value;
            });
            return Sanitize(s);
        }

        /// <summary>Thay ký tự cấm (\ / : * ? " &lt; &gt; | và ký tự điều khiển) bằng "_", bỏ dấu chấm/khoảng trắng cuối.</summary>
        public static string Sanitize(string? name)
        {
            var sb = new StringBuilder((name ?? string.Empty).Length);
            foreach (char c in name ?? string.Empty)
                sb.Append(Array.IndexOf(Invalid, c) >= 0 || char.IsControl(c) ? '_' : c);
            string s = sb.ToString().Trim().TrimEnd('.', ' ');
            if (s.Length > 150) s = s.Substring(0, 150).TrimEnd('.', ' ');
            return s.Length == 0 ? "BanIn" : s;
        }

        /// <summary>Làm tên duy nhất (không phân biệt hoa thường): trùng thì thêm _2, _3...</summary>
        public static List<string> MakeUnique(IEnumerable<string> names)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            foreach (var n in names)
            {
                string candidate = n;
                for (int k = 2; !used.Add(candidate); k++) candidate = n + "_" + k.ToString(CultureInfo.InvariantCulture);
                result.Add(candidate);
            }
            return result;
        }
    }
}
