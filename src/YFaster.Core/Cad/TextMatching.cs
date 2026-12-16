using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YFaster.Core.Cad
{
    /// <summary>Khớp tên theo mẫu ký tự đại diện kiểu AutoCAD: <c>*</c> (chuỗi bất kỳ), <c>?</c> (1 ký tự), nhiều mẫu ngăn bằng dấu phẩy.</summary>
    public static class WildcardMatcher
    {
        /// <summary>Tạo hàm khớp. Mẫu rỗng = nhận mọi tên. Không phân biệt hoa thường.</summary>
        public static Func<string?, bool> Create(string? patterns)
        {
            var parts = (patterns ?? string.Empty)
                .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => p.Length > 0)
                .ToList();
            if (parts.Count == 0) return _ => true;

            var regexes = parts.Select(p => new Regex("^" + ToRegex(p) + "$",
                                                       RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).ToList();
            return name => name != null && regexes.Any(r => r.IsMatch(name));
        }

        public static bool IsMatch(string? name, string? patterns) => Create(patterns)(name);

        private static string ToRegex(string pattern)
        {
            var sb = new StringBuilder();
            foreach (char c in pattern)
            {
                if (c == '*') sb.Append(".*");
                else if (c == '?') sb.Append('.');
                else sb.Append(Regex.Escape(c.ToString()));
            }
            return sb.ToString();
        }
    }

    /// <summary>So sánh chuỗi "tự nhiên": "TO 2" đứng trước "TO 10". Không phân biệt hoa thường.</summary>
    public sealed class NaturalStringComparer : IComparer<string?>
    {
        public static readonly NaturalStringComparer Instance = new NaturalStringComparer();

        public int Compare(string? x, string? y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return -1;
            if (y == null) return 1;
            int i = 0, j = 0;
            while (i < x.Length && j < y.Length)
            {
                if (char.IsDigit(x[i]) && char.IsDigit(y[j]))
                {
                    int si = i, sj = j;
                    while (i < x.Length && char.IsDigit(x[i])) i++;
                    while (j < y.Length && char.IsDigit(y[j])) j++;
                    string a = x.Substring(si, i - si).TrimStart('0'), b = y.Substring(sj, j - sj).TrimStart('0');
                    if (a.Length != b.Length) return a.Length.CompareTo(b.Length);
                    int c = string.CompareOrdinal(a, b);
                    if (c != 0) return c;
                }
                else
                {
                    int c = string.Compare(x[i].ToString(), y[j].ToString(), CultureInfo.InvariantCulture, CompareOptions.IgnoreCase);
                    if (c != 0) return c;
                    i++;
                    j++;
                }
            }
            return (x.Length - i).CompareTo(y.Length - j);
        }
    }
}
