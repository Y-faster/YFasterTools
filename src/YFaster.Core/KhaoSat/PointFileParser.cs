using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace YFaster.Core.KhaoSat
{
    /// <summary>
    /// Đọc tệp điểm đo dạng văn bản (TXT/CSV) theo các mẫu thường gặp ở VN:
    /// "STT X Y Z [Mô tả]" (X = Bắc), Civil 3D PNEZD/PENZD, có hoặc không có dòng tiêu đề,
    /// phân cách bằng phẩy, chấm phẩy, tab hoặc khoảng trắng; số thập phân dấu chấm
    /// (dấu phẩy thập phân được chấp nhận khi cột không phân cách bằng dấu phẩy).
    /// </summary>
    public static class PointFileParser
    {
        private const int SniffLines = 50;

        /// <summary>Đọc tệp: UTF-8 (có/không BOM); nếu không phải UTF-8 hợp lệ thì đọc theo mã trang mặc định của hệ thống.</summary>
        public static PointParseResult ParseFile(string path, PointColumnOrder order = PointColumnOrder.TuDong,
                                                 PointDelimiter delimiter = PointDelimiter.TuDong)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Đường dẫn tệp rỗng.", nameof(path));
            return Parse(ReadText(path), order, delimiter);
        }

        public static string ReadText(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            try
            {
                var strict = new UTF8Encoding(false, true);
                int offset = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
                return strict.GetString(bytes, offset, bytes.Length - offset);
            }
            catch (DecoderFallbackException)
            {
                // Tệp ANSI cũ (TCVN3/VNI/Windows-1258...): chỉ ảnh hưởng cột mô tả.
                return Encoding.Default.GetString(bytes);
            }
        }

        public static PointParseResult Parse(string text, PointColumnOrder order = PointColumnOrder.TuDong,
                                             PointDelimiter delimiter = PointDelimiter.TuDong)
        {
            var result = new PointParseResult();
            var lines = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            var content = new List<KeyValuePair<int, string>>();
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (l.Length == 0) continue;
                if (l.StartsWith("#", StringComparison.Ordinal) || l.StartsWith("//", StringComparison.Ordinal))
                {
                    result.SkippedLines++;
                    continue;
                }
                content.Add(new KeyValuePair<int, string>(i + 1, l));
            }

            if (delimiter == PointDelimiter.TuDong) delimiter = DetectDelimiter(content.Take(SniffLines).Select(c => c.Value));
            result.Delimiter = delimiter;

            var rows = content.Select(c => new Row(c.Key, c.Value, Split(c.Value, delimiter), delimiter)).ToList();

            // Dòng tiêu đề: các dòng đầu không có đủ 3 số liên tiếp
            int start = 0;
            while (start < rows.Count && start < 5 && !rows[start].HasCoordinateTriple())
            {
                result.SkippedLines++;
                start++;
            }
            rows = rows.Skip(start).ToList();

            if (order == PointColumnOrder.TuDong) order = DetectOrder(rows, result.Notes);
            result.Order = order;

            bool hasName = order == PointColumnOrder.PNEZD || order == PointColumnOrder.PENZD;
            bool northFirst = order == PointColumnOrder.PNEZD || order == PointColumnOrder.NEZD;
            int c0 = hasName ? 1 : 0;
            int auto = 0;
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var r in rows)
            {
                auto++;
                if (r.Tokens.Count < c0 + 3)
                {
                    result.Errors.Add(Error(r, "Thiếu cột: cần " + (c0 + 3) + " cột trở lên, có " + r.Tokens.Count + "."));
                    continue;
                }
                if (!r.TryNumber(c0, out double a) || !r.TryNumber(c0 + 1, out double b) || !r.TryNumber(c0 + 2, out double z))
                {
                    result.Errors.Add(Error(r, "Tọa độ/cao độ không phải số."));
                    continue;
                }
                string name = hasName ? r.Tokens[0] : string.Empty;
                if (name.Length == 0) name = auto.ToString(CultureInfo.InvariantCulture);
                string desc = r.Tokens.Count > c0 + 3 ? string.Join(" ", r.Tokens.Skip(c0 + 3)).Trim() : string.Empty;
                result.Points.Add(new SurveyPoint
                {
                    Name = name,
                    Northing = northFirst ? a : b,
                    Easting = northFirst ? b : a,
                    Elevation = z,
                    Description = desc,
                    Line = r.LineNo,
                });
            }
            return result;
        }

        private static PointParseError Error(Row r, string reason) => new PointParseError
        {
            Line = r.LineNo,
            Text = r.Raw.Length > 120 ? r.Raw.Substring(0, 120) + "…" : r.Raw,
            Reason = reason,
        };

        public static PointDelimiter DetectDelimiter(IEnumerable<string> sample)
        {
            var list = sample.ToList();
            if (list.Count == 0) return PointDelimiter.KhoangTrang;
            if (list.Count(l => l.IndexOf('\t') >= 0) * 2 >= list.Count) return PointDelimiter.Tab;
            if (list.Count(l => l.IndexOf(';') >= 0) * 2 >= list.Count) return PointDelimiter.ChamPhay;
            if (list.Count(l => l.IndexOf(',') >= 0) * 2 >= list.Count) return PointDelimiter.Phay;
            return PointDelimiter.KhoangTrang;
        }

        internal static List<string> Split(string line, PointDelimiter d)
        {
            IEnumerable<string> parts;
            switch (d)
            {
                case PointDelimiter.Tab: parts = line.Split('\t'); break;
                case PointDelimiter.ChamPhay: parts = line.Split(';'); break;
                case PointDelimiter.Phay: parts = SplitCsv(line); break;
                default: parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); break;
            }
            var tokens = parts.Select(p => p.Trim().Trim('"').Trim()).ToList();
            // Bỏ cột rỗng ở cuối (dấu phân cách thừa cuối dòng)
            while (tokens.Count > 0 && tokens[tokens.Count - 1].Length == 0) tokens.RemoveAt(tokens.Count - 1);
            return tokens;
        }

        private static IEnumerable<string> SplitCsv(string line)
        {
            var sb = new StringBuilder();
            bool q = false;
            foreach (char ch in line)
            {
                if (ch == '"') { q = !q; continue; }
                if (ch == ',' && !q) { yield return sb.ToString(); sb.Clear(); continue; }
                sb.Append(ch);
            }
            yield return sb.ToString();
        }

        internal static bool TryParseNumber(string s, bool allowCommaDecimal, out double v)
        {
            s = (s ?? string.Empty).Trim();
            if (allowCommaDecimal && s.IndexOf(',') >= 0 && s.IndexOf('.') < 0) s = s.Replace(',', '.');
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)
                   && !double.IsNaN(v) && !double.IsInfinity(v);
        }

        /// <summary>
        /// Nhận dạng thứ tự cột từ các dòng dữ liệu:
        /// - Có tên điểm khi cột 1..3 đều là số và cột 0 không phải tọa độ có phần thập phân lớn (> 1000).
        /// - Bắc trước hay Đông trước: theo VN2000 (múi 3°/6°, dịch Đông 500 km) tọa độ Bắc ~ 0,9–2,6 triệu m,
        ///   Đông ~ 0,1–0,9 triệu m; cột lớn hơn rõ rệt là Bắc. Không phân biệt được (tọa độ giả định) thì
        ///   mặc định Bắc trước theo thói quen "X Y Z" của trắc địa VN và ghi chú cho người dùng.
        /// </summary>
        internal static PointColumnOrder DetectOrder(IReadOnlyList<Row> rows, List<string> notes)
        {
            var sample = rows.Take(200).ToList();
            int withName = 0, withoutName = 0;
            foreach (var r in sample)
            {
                bool t1 = r.TryNumber(1, out _) && r.TryNumber(2, out _) && r.TryNumber(3, out _);
                bool t0 = r.TryNumber(0, out double v0) && r.TryNumber(1, out _) && r.TryNumber(2, out _);
                bool firstLooksCoordinate = t0 && Math.Abs(v0) > 1000 && r.Tokens[0].IndexOfAny(new[] { '.', ',' }) >= 0;
                if (t1 && !firstLooksCoordinate) withName++;
                else if (t0) withoutName++;
            }
            bool hasName = withName >= withoutName;

            int c0 = hasName ? 1 : 0;
            var a = new List<double>();
            var b = new List<double>();
            foreach (var r in sample)
            {
                if (r.TryNumber(c0, out double va) && r.TryNumber(c0 + 1, out double vb)) { a.Add(Math.Abs(va)); b.Add(Math.Abs(vb)); }
            }

            bool northFirst = true;
            if (a.Count > 0)
            {
                double ma = Median(a), mb = Median(b);
                bool vnA = ma >= 800000 && ma <= 2700000, vnB = mb >= 800000 && mb <= 2700000;
                bool eA = ma >= 100000 && ma < 1000000, eB = mb >= 100000 && mb < 1000000;
                if (vnA && eB && ma > mb) northFirst = true;
                else if (vnB && eA && mb > ma) northFirst = false;
                else notes.Add("Không phân biệt được cột Bắc/Đông theo độ lớn tọa độ (có thể là tọa độ giả định): "
                               + "đang hiểu cột thứ nhất là X (Bắc), cột thứ hai là Y (Đông). Nếu sai, chọn lại thứ tự cột.");
            }

            notes.Add("Nhận dạng cột: " + (hasName ? "có" : "không có") + " tên điểm, "
                      + (northFirst ? "Bắc (X) trước Đông (Y)" : "Đông (Y) trước Bắc (X)") + ".");
            if (hasName) return northFirst ? PointColumnOrder.PNEZD : PointColumnOrder.PENZD;
            return northFirst ? PointColumnOrder.NEZD : PointColumnOrder.ENZD;
        }

        private static double Median(List<double> v)
        {
            var s = v.OrderBy(x => x).ToList();
            int n = s.Count;
            return n % 2 == 1 ? s[n / 2] : (s[(n / 2) - 1] + s[n / 2]) / 2;
        }

        internal sealed class Row
        {
            private readonly bool _commaDecimal;

            public Row(int lineNo, string raw, List<string> tokens, PointDelimiter d)
            {
                LineNo = lineNo;
                Raw = raw;
                Tokens = tokens;
                _commaDecimal = d != PointDelimiter.Phay;
            }

            public int LineNo { get; }
            public string Raw { get; }
            public List<string> Tokens { get; }

            public bool TryNumber(int i, out double v)
            {
                v = 0;
                return i < Tokens.Count && TryParseNumber(Tokens[i], _commaDecimal, out v);
            }

            public bool HasCoordinateTriple()
            {
                for (int i = 0; i + 2 < Tokens.Count && i <= 1; i++)
                    if (TryNumber(i, out _) && TryNumber(i + 1, out _) && TryNumber(i + 2, out _)) return true;
                return false;
            }
        }
    }
}
