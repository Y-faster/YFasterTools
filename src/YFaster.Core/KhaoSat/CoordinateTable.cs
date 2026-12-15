using System;
using System.Collections.Generic;
using System.Linq;
using YFaster.Core.Export;

namespace YFaster.Core.KhaoSat
{
    /// <summary>Bảng tọa độ điểm theo quy ước VN: X = Bắc, Y = Đông.</summary>
    public static class CoordinateTable
    {
        public static readonly string[] Headers = { "STT", "Tên điểm", "X (m)", "Y (m)", "Cao độ (m)", "Mô tả" };

        public static List<CoordinateRow> Build(IEnumerable<SurveyPoint> points, bool sortByName)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));
            IEnumerable<SurveyPoint> seq = points.Where(p => p != null);
            if (sortByName) seq = seq.OrderBy(p => p.Name ?? string.Empty, NaturalStringComparer.Instance);
            int no = 0;
            return seq.Select(p => new CoordinateRow
            {
                No = ++no,
                Name = p.Name ?? string.Empty,
                X = p.Northing,
                Y = p.Easting,
                Z = p.Elevation,
                Description = p.Description ?? string.Empty,
            }).ToList();
        }

        /// <summary>Ghi bảng ra sheet Excel với định dạng số theo số chữ số thập phân.</summary>
        public static XlsxSheet ToSheet(XlsxWorkbook wb, IReadOnlyList<CoordinateRow> rows, string title, int coordDecimals, int elevDecimals)
        {
            var sh = wb.AddSheet("Toa do");
            if (!string.IsNullOrWhiteSpace(title)) sh.TitleLines.Add(title);
            sh.TitleLines.Add("Hệ tọa độ theo quy ước trắc địa: X hướng Bắc, Y hướng Đông.");
            sh.Headers.AddRange(Headers);
            sh.ColumnFormats[2] = NumberFormat(coordDecimals);
            sh.ColumnFormats[3] = NumberFormat(coordDecimals);
            sh.ColumnFormats[4] = NumberFormat(elevDecimals);
            sh.ColumnWidths[0] = 6;
            sh.ColumnWidths[1] = 12;
            sh.ColumnWidths[2] = 15;
            sh.ColumnWidths[3] = 15;
            sh.ColumnWidths[4] = 12;
            sh.ColumnWidths[5] = 20;
            foreach (var r in rows) sh.AddRow(r.No, r.Name, r.X, r.Y, r.Z, r.Description);
            return sh;
        }

        /// <summary>Mã định dạng Excel với n chữ số thập phân: 0 → "0", 3 → "0.000".</summary>
        public static string NumberFormat(int decimals)
        {
            int n = Math.Max(0, Math.Min(10, decimals));
            return n == 0 ? "0" : "0." + new string('0', n);
        }
    }

    /// <summary>So sánh chuỗi theo thứ tự tự nhiên: "P2" trước "P10".</summary>
    public sealed class NaturalStringComparer : IComparer<string>
    {
        public static readonly NaturalStringComparer Instance = new NaturalStringComparer();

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
                    int c = string.Compare(a[i].ToString(), b[j].ToString(), StringComparison.CurrentCultureIgnoreCase);
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }
    }
}
