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

        public static string ToCsv(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", headers.Select(QuoteCsv)));
            foreach (var r in rows) sb.AppendLine(string.Join(",", r.Select(QuoteCsv)));
            return sb.ToString();
        }

        private static string CleanTsv(string? s) => (s ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

        private static string QuoteCsv(string? s)
        {
            s ??= string.Empty;
            bool needs = s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0;
            return needs ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }
}
