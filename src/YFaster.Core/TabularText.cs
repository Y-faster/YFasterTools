using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace YFaster.Core
{
    /// <summary>Xuất bảng ra TSV (dán thẳng vào Excel) hoặc CSV.</summary>
    public static class TabularText
    {
        public static string ToTsv(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join("\t", headers.Select(CleanTsv)));
            foreach (var r in rows) sb.AppendLine(string.Join("\t", r.Select(CleanTsv)));
            return sb.ToString();
        }

        /// <summary>CSV dùng dấu phẩy làm phân cách.</summary>
        public static string ToCsv(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
            => ToCsv(headers, rows, ',');

        /// <summary>
        /// CSV với dấu phân cách tùy chọn (ví dụ ';' cho vùng vi-VN, nơi Excel dùng ';' khi mở file CSV).
        /// Ô được đặt trong nháy kép khi chứa dấu phân cách, nháy kép hoặc xuống dòng.
        /// </summary>
        public static string ToCsv(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows, char separator)
        {
            string sep = separator.ToString();
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(sep, headers.Select(h => QuoteCsv(h, separator))));
            foreach (var r in rows) sb.AppendLine(string.Join(sep, r.Select(c => QuoteCsv(c, separator))));
            return sb.ToString();
        }

        private static string CleanTsv(string? s) => (s ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

        private static string QuoteCsv(string? s, char separator)
        {
            s ??= string.Empty;
            bool needs = s.IndexOfAny(new[] { separator, '"', '\r', '\n' }) >= 0;
            return needs ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }
}
