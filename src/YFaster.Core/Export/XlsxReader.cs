using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;

namespace YFaster.Core.Export
{
    /// <summary>
    /// Đọc giá trị ô của một sheet .xlsx thành lưới chuỗi (không thư viện ngoài, chỉ System.IO.Compression + XmlReader).
    /// Hỗ trợ: chuỗi chia sẻ, chuỗi trong ô (inlineStr), số, logic, kết quả công thức đã lưu, ngày (định dạng ngày dựng sẵn
    /// hoặc tự tạo có d/m/y → dd/MM/yyyy). Không đọc định dạng hiển thị khác (số giữ dạng thô, dấu chấm thập phân).
    /// </summary>
    public static class XlsxReader
    {
        private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        /// <summary>Tên các sheet theo thứ tự trong workbook.</summary>
        public static List<string> SheetNames(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                return ReadSheets(zip).Select(s => s.Key).ToList();
        }

        /// <summary>Đọc sheet theo tên (null = sheet đầu tiên). Mở tệp chia sẻ đọc nên đọc được cả khi Excel đang mở.</summary>
        public static List<List<string>> ReadSheet(string path, string? sheetName = null)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                return ReadSheet(fs, sheetName);
        }

        public static List<List<string>> ReadSheet(Stream stream, string? sheetName = null)
        {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, true))
            {
                var sheets = ReadSheets(zip);
                if (sheets.Count == 0) throw new InvalidDataException("Tệp .xlsx không có sheet nào.");
                var target = sheetName == null
                    ? sheets[0]
                    : sheets.FirstOrDefault(s => string.Equals(s.Key, sheetName, StringComparison.OrdinalIgnoreCase));
                if (target.Key == null) throw new InvalidDataException("Không có sheet \"" + sheetName + "\".");

                var entry = zip.GetEntry(target.Value) ?? throw new InvalidDataException("Thiếu " + target.Value + " trong tệp .xlsx.");
                var shared = ReadSharedStrings(zip);
                var dateStyles = ReadDateStyles(zip);
                using (var s = entry.Open()) return ReadCells(s, shared, dateStyles);
            }
        }

        /// <summary>Danh sách (tên sheet, đường dẫn phần XML trong gói).</summary>
        private static List<KeyValuePair<string, string>> ReadSheets(ZipArchive zip)
        {
            var rels = new Dictionary<string, string>(StringComparer.Ordinal);
            var relEntry = zip.GetEntry("xl/_rels/workbook.xml.rels");
            if (relEntry != null)
            {
                using (var s = relEntry.Open())
                using (var xr = XmlReader.Create(s, Settings()))
                {
                    while (xr.Read())
                    {
                        if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "Relationship")
                        {
                            string? id = xr.GetAttribute("Id"), target = xr.GetAttribute("Target");
                            if (id != null && target != null) rels[id] = NormalizeTarget(target);
                        }
                    }
                }
            }

            var list = new List<KeyValuePair<string, string>>();
            var wb = zip.GetEntry("xl/workbook.xml") ?? throw new InvalidDataException("Không phải tệp .xlsx hợp lệ (thiếu xl/workbook.xml).");
            using (var s = wb.Open())
            using (var xr = XmlReader.Create(s, Settings()))
            {
                int n = 0;
                while (xr.Read())
                {
                    if (xr.NodeType != XmlNodeType.Element || xr.LocalName != "sheet") continue;
                    n++;
                    string name = xr.GetAttribute("name") ?? ("Sheet" + n);
                    string? rid = xr.GetAttribute("id", RelNs);
                    string path = rid != null && rels.TryGetValue(rid, out var t) ? t : "xl/worksheets/sheet" + n + ".xml";
                    list.Add(new KeyValuePair<string, string>(name, path));
                }
            }
            return list;
        }

        private static string NormalizeTarget(string target)
        {
            string t = target.Replace('\\', '/');
            if (t.StartsWith("/", StringComparison.Ordinal)) return t.TrimStart('/');
            return t.StartsWith("xl/", StringComparison.Ordinal) ? t : "xl/" + t;
        }

        private static List<string> ReadSharedStrings(ZipArchive zip)
        {
            var list = new List<string>();
            var e = zip.GetEntry("xl/sharedStrings.xml");
            if (e == null) return list;
            using (var s = e.Open())
            using (var xr = XmlReader.Create(s, Settings()))
            {
                while (xr.Read())
                {
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "si")
                        list.Add(ReadStringItem(xr));
                }
            }
            return list;
        }

        /// <summary>Đọc nội dung chữ của &lt;si&gt; hoặc &lt;is&gt; (gồm rich text &lt;r&gt;&lt;t&gt;, bỏ phiên âm &lt;rPh&gt;).</summary>
        private static string ReadStringItem(XmlReader xr)
        {
            if (xr.IsEmptyElement) return string.Empty;
            var sb = new StringBuilder();
            int depth = xr.Depth;
            bool inPhonetic = false, advance = true;
            while (true)
            {
                // ReadElementContentAsString đã đưa reader sang nút kế tiếp: không Read thêm, tránh bỏ sót thẻ đóng.
                if (advance && !xr.Read()) break;
                advance = true;
                if (xr.NodeType == XmlNodeType.EndElement && xr.Depth == depth) break;
                if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "rPh" && !xr.IsEmptyElement) inPhonetic = true;
                else if (xr.NodeType == XmlNodeType.EndElement && xr.LocalName == "rPh") inPhonetic = false;
                else if (!inPhonetic && xr.NodeType == XmlNodeType.Element && xr.LocalName == "t" && !xr.IsEmptyElement)
                {
                    sb.Append(xr.ReadElementContentAsString());
                    advance = false;
                }
            }
            return sb.ToString();
        }

        /// <summary>Chỉ số style (cellXfs) có định dạng ngày.</summary>
        private static HashSet<int> ReadDateStyles(ZipArchive zip)
        {
            var result = new HashSet<int>();
            var e = zip.GetEntry("xl/styles.xml");
            if (e == null) return result;
            var customDate = new HashSet<int>();
            using (var s = e.Open())
            using (var xr = XmlReader.Create(s, Settings()))
            {
                bool inCellXfs = false;
                int xfIndex = 0;
                while (xr.Read())
                {
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "numFmt")
                    {
                        if (int.TryParse(xr.GetAttribute("numFmtId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
                            && IsDateFormat(xr.GetAttribute("formatCode"))) customDate.Add(id);
                    }
                    else if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "cellXfs")
                    {
                        inCellXfs = !xr.IsEmptyElement;
                    }
                    else if (xr.NodeType == XmlNodeType.EndElement && xr.LocalName == "cellXfs")
                    {
                        inCellXfs = false;
                    }
                    else if (inCellXfs && xr.NodeType == XmlNodeType.Element && xr.LocalName == "xf")
                    {
                        if (int.TryParse(xr.GetAttribute("numFmtId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int fmt)
                            && ((fmt >= 14 && fmt <= 22) || (fmt >= 45 && fmt <= 47) || customDate.Contains(fmt)))
                            result.Add(xfIndex);
                        xfIndex++;
                    }
                }
            }
            return result;
        }

        /// <summary>Mã định dạng tự tạo là ngày/giờ: có d, m, y, h hoặc s ngoài phần trong ngoặc kép/vuông.</summary>
        internal static bool IsDateFormat(string? code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            bool inQuote = false, inBracket = false;
            foreach (char ch in code!)
            {
                if (ch == '"') inQuote = !inQuote;
                else if (!inQuote && ch == '[') inBracket = true;
                else if (!inQuote && ch == ']') inBracket = false;
                else if (!inQuote && !inBracket && "dmyhsDMYHS".IndexOf(ch) >= 0) return true;
            }
            return false;
        }

        private static List<List<string>> ReadCells(Stream s, List<string> shared, HashSet<int> dateStyles)
        {
            var rows = new SortedDictionary<int, SortedDictionary<int, string>>();
            using (var xr = XmlReader.Create(s, Settings()))
            {
                int implicitRow = 0, implicitCol = 0;
                while (xr.Read())
                {
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "row")
                    {
                        implicitRow = int.TryParse(xr.GetAttribute("r"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int r)
                            ? r : implicitRow + 1;
                        implicitCol = 0;
                    }
                    else if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "c")
                    {
                        string? refAttr = xr.GetAttribute("r");
                        int row = implicitRow, col = implicitCol + 1;
                        if (refAttr != null && TryParseRef(refAttr, out int rr, out int cc)) { row = rr; col = cc; }
                        implicitCol = col;
                        if (row <= 0) row = implicitRow = Math.Max(1, implicitRow);

                        string type = xr.GetAttribute("t") ?? "n";
                        int style = int.TryParse(xr.GetAttribute("s"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int st) ? st : 0;
                        string? raw = null, inline = null;
                        if (!xr.IsEmptyElement)
                        {
                            int depth = xr.Depth;
                            bool advance = true;
                            while (true)
                            {
                                if (advance && !xr.Read()) break;
                                advance = true;
                                if (xr.NodeType == XmlNodeType.EndElement && xr.Depth == depth) break;
                                if (xr.NodeType != XmlNodeType.Element) continue;
                                if (xr.LocalName == "v" && !xr.IsEmptyElement)
                                {
                                    raw = xr.ReadElementContentAsString();
                                    advance = false;
                                }
                                else if (xr.LocalName == "is") inline = ReadStringItem(xr);
                            }
                        }

                        string value = Convert(type, raw, inline, style, shared, dateStyles);
                        if (value.Length == 0) continue;
                        if (!rows.TryGetValue(row, out var cols)) rows[row] = cols = new SortedDictionary<int, string>();
                        cols[col] = value;
                    }
                }
            }

            var grid = new List<List<string>>();
            if (rows.Count == 0) return grid;
            int maxRow = rows.Keys.Max();
            for (int r = 1; r <= maxRow; r++)
            {
                var line = new List<string>();
                if (rows.TryGetValue(r, out var cols))
                {
                    int maxCol = cols.Keys.Max();
                    for (int c = 1; c <= maxCol; c++) line.Add(cols.TryGetValue(c, out var v) ? v : string.Empty);
                }
                grid.Add(line);
            }
            return grid;
        }

        private static string Convert(string type, string? raw, string? inline, int style, List<string> shared, HashSet<int> dateStyles)
        {
            switch (type)
            {
                case "s":
                    return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) && i >= 0 && i < shared.Count
                        ? shared[i] : string.Empty;
                case "inlineStr":
                    return inline ?? string.Empty;
                case "b":
                    return raw == "1" ? "TRUE" : raw == "0" ? "FALSE" : raw ?? string.Empty;
                case "str":
                case "e":
                    return raw ?? string.Empty;
                default:
                    if (string.IsNullOrEmpty(raw)) return string.Empty;
                    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return raw!;
                    if (dateStyles.Contains(style) && d > 0 && d < 2958466)
                    {
                        var dt = FromOADate(d);
                        return dt.TimeOfDay == TimeSpan.Zero
                            ? dt.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                            : dt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
                    }
                    return d.ToString("G15", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>Số ngày kiểu Excel (hệ 1900) → DateTime. Dùng mốc 30/12/1899 như DateTime.FromOADate.</summary>
        private static DateTime FromOADate(double d)
        {
            var dt = new DateTime(1899, 12, 30).AddDays(Math.Floor(d));
            double frac = d - Math.Floor(d);
            return dt.AddSeconds(Math.Round(frac * 86400));
        }

        /// <summary>"B12" → hàng 12, cột 2.</summary>
        internal static bool TryParseRef(string reference, out int row, out int col)
        {
            row = col = 0;
            int i = 0;
            while (i < reference.Length && char.IsLetter(reference[i]))
            {
                col = (col * 26) + (char.ToUpperInvariant(reference[i]) - 'A' + 1);
                i++;
            }
            return i > 0 && int.TryParse(reference.Substring(i), NumberStyles.Integer, CultureInfo.InvariantCulture, out row) && row > 0;
        }

        private static XmlReaderSettings Settings() => new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreWhitespace = false,
            IgnoreComments = true,
        };
    }
}
