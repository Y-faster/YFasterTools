using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace YFaster.Core.Export
{
    /// <summary>
    /// Ghi tệp Excel .xlsx tối giản (SpreadsheetML) không cần thư viện ngoài, để Core không thêm PackageReference
    /// (tránh xung đột DLL trong tiến trình AutoCAD). Hỗ trợ: nhiều sheet, dòng tiêu đề in đậm có viền,
    /// ô chuỗi (Unicode tiếng Việt), ô số với định dạng theo cột, độ rộng cột, cố định dòng tiêu đề, dòng tiêu đề bảng (title).
    /// Không hỗ trợ công thức, gộp ô, biểu đồ (đủ cho bảng thống kê/khối lượng).
    /// </summary>
    public sealed class XlsxWorkbook
    {
        private readonly List<XlsxSheet> _sheets = new List<XlsxSheet>();
        private readonly List<string> _numFormats = new List<string>();

        public IReadOnlyList<XlsxSheet> Sheets => _sheets;

        /// <summary>Thêm sheet. Tên bị cắt còn 31 ký tự, bỏ ký tự cấm []:*?/\ và tự thêm số nếu trùng.</summary>
        public XlsxSheet AddSheet(string name)
        {
            string clean = CleanSheetName(name);
            string unique = clean;
            for (int n = 2; _sheets.Exists(s => string.Equals(s.Name, unique, StringComparison.OrdinalIgnoreCase)); n++)
            {
                string suffix = " (" + n + ")";
                unique = (clean.Length + suffix.Length > 31 ? clean.Substring(0, 31 - suffix.Length) : clean) + suffix;
            }
            var sheet = new XlsxSheet(unique);
            _sheets.Add(sheet);
            return sheet;
        }

        public void Save(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Đường dẫn tệp rỗng.", nameof(path));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                Save(fs);
        }

        public void Save(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            if (_sheets.Count == 0) AddSheet("Sheet1");

            // Đăng ký định dạng số trước khi ghi styles.xml
            _numFormats.Clear();
            foreach (var s in _sheets)
                foreach (var f in s.ColumnFormats.Values)
                    if (!string.IsNullOrEmpty(f) && !_numFormats.Contains(f)) _numFormats.Add(f);

            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true, Encoding.UTF8))
            {
                Write(zip, "[Content_Types].xml", ContentTypes());
                Write(zip, "_rels/.rels",
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>"
                    + "</Relationships>");
                Write(zip, "xl/workbook.xml", WorkbookXml());
                Write(zip, "xl/_rels/workbook.xml.rels", WorkbookRels());
                Write(zip, "xl/styles.xml", StylesXml());
                for (int i = 0; i < _sheets.Count; i++)
                    Write(zip, "xl/worksheets/sheet" + (i + 1) + ".xml", SheetXml(_sheets[i]));
            }
        }

        // ---- Kiểu ô (cellXfs): 0 thường, 1 tiêu đề cột (đậm, nền, viền), 2 tiêu đề bảng (đậm, cỡ 13),
        //      3 chuỗi có viền, 4 dòng tổng (đậm, viền), 5.. số có viền theo _numFormats (2 kiểu mỗi định dạng: thường, đậm)
        private const int StyleHeader = 1, StyleTitle = 2, StyleText = 3, StyleTextBold = 4, StyleNumberBase = 5;

        private int NumberStyle(string? format, bool bold)
        {
            if (string.IsNullOrEmpty(format)) return bold ? StyleTextBold : StyleText; // số không định dạng: kiểu General có viền
            int idx = _numFormats.IndexOf(format!);
            return StyleNumberBase + idx * 2 + (bold ? 1 : 0);
        }

        private string ContentTypes()
        {
            var sb = new StringBuilder();
            sb.Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
            sb.Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>");
            sb.Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
            sb.Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>");
            sb.Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
            for (int i = 0; i < _sheets.Count; i++)
                sb.Append("<Override PartName=\"/xl/worksheets/sheet" + (i + 1) + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            sb.Append("</Types>");
            return sb.ToString();
        }

        private string WorkbookXml()
        {
            var sb = new StringBuilder();
            sb.Append("<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
            for (int i = 0; i < _sheets.Count; i++)
                sb.Append("<sheet name=\"" + Esc(_sheets[i].Name) + "\" sheetId=\"" + (i + 1) + "\" r:id=\"rId" + (i + 1) + "\"/>");
            sb.Append("</sheets></workbook>");
            return sb.ToString();
        }

        private string WorkbookRels()
        {
            var sb = new StringBuilder();
            sb.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
            for (int i = 0; i < _sheets.Count; i++)
                sb.Append("<Relationship Id=\"rId" + (i + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet" + (i + 1) + ".xml\"/>");
            sb.Append("<Relationship Id=\"rId" + (_sheets.Count + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
            sb.Append("</Relationships>");
            return sb.ToString();
        }

        private string StylesXml()
        {
            var sb = new StringBuilder();
            sb.Append("<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            if (_numFormats.Count > 0)
            {
                sb.Append("<numFmts count=\"" + _numFormats.Count + "\">");
                for (int i = 0; i < _numFormats.Count; i++)
                    sb.Append("<numFmt numFmtId=\"" + (164 + i) + "\" formatCode=\"" + Esc(_numFormats[i]) + "\"/>");
                sb.Append("</numFmts>");
            }
            sb.Append("<fonts count=\"3\">");
            sb.Append("<font><sz val=\"11\"/><name val=\"Times New Roman\"/></font>");
            sb.Append("<font><b/><sz val=\"11\"/><name val=\"Times New Roman\"/></font>");
            sb.Append("<font><b/><sz val=\"13\"/><name val=\"Times New Roman\"/></font>");
            sb.Append("</fonts>");
            sb.Append("<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>");
            sb.Append("<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFD9E1F2\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>");
            sb.Append("<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border>");
            sb.Append("<border><left style=\"thin\"/><right style=\"thin\"/><top style=\"thin\"/><bottom style=\"thin\"/><diagonal/></border></borders>");
            sb.Append("<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>");
            int count = StyleNumberBase + _numFormats.Count * 2;
            sb.Append("<cellXfs count=\"" + count + "\">");
            sb.Append("<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>");
            sb.Append("<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>");
            sb.Append("<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>");
            sb.Append("<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\"/>");
            sb.Append("<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyBorder=\"1\"/>");
            for (int i = 0; i < _numFormats.Count; i++)
            {
                sb.Append("<xf numFmtId=\"" + (164 + i) + "\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyBorder=\"1\"/>");
                sb.Append("<xf numFmtId=\"" + (164 + i) + "\" fontId=\"1\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyBorder=\"1\"/>");
            }
            sb.Append("</cellXfs>");
            sb.Append("<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>");
            sb.Append("</styleSheet>");
            return sb.ToString();
        }

        private string SheetXml(XlsxSheet s)
        {
            var sb = new StringBuilder();
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");

            int rowNo = 0;
            int titleRows = s.TitleLines.Count + (s.TitleLines.Count > 0 ? 1 : 0);
            int headerRow = titleRows + 1;
            if (s.Headers.Count > 0)
            {
                sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"" + headerRow
                          + "\" topLeftCell=\"A" + (headerRow + 1) + "\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            }

            int colCount = s.Headers.Count;
            foreach (var r in s.Rows) if (r.Values.Count > colCount) colCount = r.Values.Count;
            if (colCount > 0)
            {
                sb.Append("<cols>");
                for (int c = 0; c < colCount; c++)
                {
                    double w = s.ColumnWidths.TryGetValue(c, out var cw) ? cw : AutoWidth(s, c);
                    sb.Append("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + F(w) + "\" customWidth=\"1\"/>");
                }
                sb.Append("</cols>");
            }

            sb.Append("<sheetData>");
            foreach (string t in s.TitleLines)
            {
                rowNo++;
                sb.Append("<row r=\"" + rowNo + "\">");
                AppendCell(sb, rowNo, 0, t, StyleTitle, StyleTitle);
                sb.Append("</row>");
            }
            if (s.TitleLines.Count > 0) rowNo++; // dòng trống ngăn tiêu đề và bảng

            if (s.Headers.Count > 0)
            {
                rowNo++;
                sb.Append("<row r=\"" + rowNo + "\">");
                for (int c = 0; c < s.Headers.Count; c++) AppendCell(sb, rowNo, c, s.Headers[c], StyleHeader, StyleHeader);
                sb.Append("</row>");
            }
            foreach (var r in s.Rows)
            {
                rowNo++;
                sb.Append("<row r=\"" + rowNo + "\">");
                for (int c = 0; c < r.Values.Count; c++)
                {
                    s.ColumnFormats.TryGetValue(c, out var fmt);
                    int numStyle = NumberStyle(fmt, r.Bold);
                    AppendCell(sb, rowNo, c, r.Values[c], r.Bold ? StyleTextBold : StyleText, numStyle);
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData>");
            sb.Append("<pageMargins left=\"0.7\" right=\"0.5\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/>");
            sb.Append("</worksheet>");
            return sb.ToString();
        }

        private static void AppendCell(StringBuilder sb, int row, int col, object? value, int textStyle, int numberStyle)
        {
            string r = ColumnName(col) + row.ToString(CultureInfo.InvariantCulture);
            switch (value)
            {
                case null:
                    sb.Append("<c r=\"" + r + "\" s=\"" + textStyle + "\"/>");
                    return;
                case double d when !double.IsNaN(d) && !double.IsInfinity(d):
                    sb.Append("<c r=\"" + r + "\" s=\"" + numberStyle + "\"><v>" + d.ToString("R", CultureInfo.InvariantCulture) + "</v></c>");
                    return;
                case float f when !float.IsNaN(f) && !float.IsInfinity(f):
                    sb.Append("<c r=\"" + r + "\" s=\"" + numberStyle + "\"><v>" + ((double)f).ToString("R", CultureInfo.InvariantCulture) + "</v></c>");
                    return;
                case int i:
                    sb.Append("<c r=\"" + r + "\" s=\"" + numberStyle + "\"><v>" + i.ToString(CultureInfo.InvariantCulture) + "</v></c>");
                    return;
                case long l:
                    sb.Append("<c r=\"" + r + "\" s=\"" + numberStyle + "\"><v>" + l.ToString(CultureInfo.InvariantCulture) + "</v></c>");
                    return;
                case decimal m:
                    sb.Append("<c r=\"" + r + "\" s=\"" + numberStyle + "\"><v>" + m.ToString(CultureInfo.InvariantCulture) + "</v></c>");
                    return;
                case bool b:
                    sb.Append("<c r=\"" + r + "\" s=\"" + textStyle + "\" t=\"b\"><v>" + (b ? "1" : "0") + "</v></c>");
                    return;
                default:
                    string text = Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty;
                    sb.Append("<c r=\"" + r + "\" s=\"" + textStyle + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + Esc(text) + "</t></is></c>");
                    return;
            }
        }

        private static double AutoWidth(XlsxSheet s, int c)
        {
            int len = c < s.Headers.Count ? Longest(s.Headers[c]) : 0;
            int scanned = 0;
            foreach (var r in s.Rows)
            {
                if (c < r.Values.Count)
                {
                    object? v = r.Values[c];
                    int l = v is string str ? str.Length : (v == null ? 0 : 12);
                    if (l > len) len = l;
                }
                if (++scanned > 500) break;
            }
            return Math.Max(8, Math.Min(60, len + 2));
        }

        private static int Longest(string text)
        {
            int max = 0;
            foreach (var part in (text ?? string.Empty).Split('\n')) if (part.Length > max) max = part.Length;
            return max;
        }

        /// <summary>Tên cột Excel từ chỉ số 0: 0 → A, 25 → Z, 26 → AA.</summary>
        public static string ColumnName(int index)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            var sb = new StringBuilder();
            int n = index + 1;
            while (n > 0)
            {
                int rem = (n - 1) % 26;
                sb.Insert(0, (char)('A' + rem));
                n = (n - 1) / 26;
            }
            return sb.ToString();
        }

        private static string CleanSheetName(string? name)
        {
            var sb = new StringBuilder();
            foreach (char ch in name ?? string.Empty)
                sb.Append("[]:*?/\\".IndexOf(ch) >= 0 || char.IsControl(ch) ? '_' : ch);
            string s = sb.ToString().Trim().Trim('\'');
            if (s.Length == 0) s = "Sheet";
            return s.Length > 31 ? s.Substring(0, 31) : s;
        }

        private static void Write(ZipArchive zip, string entryName, string xml)
        {
            var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
            using (var w = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
            {
                w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n");
                w.Write(xml);
            }
        }

        private static string F(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>Thoát ký tự XML và bỏ ký tự điều khiển không hợp lệ trong XML 1.0.</summary>
        internal static string Esc(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    default:
                        if (ch < 0x20 && ch != '\t' && ch != '\n' && ch != '\r') continue;
                        sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>Một sheet: các dòng tiêu đề bảng (tùy chọn), một dòng tiêu đề cột, các dòng dữ liệu.</summary>
    public sealed class XlsxSheet
    {
        internal XlsxSheet(string name) { Name = name; }

        public string Name { get; }
        /// <summary>Dòng tiêu đề bảng in đậm phía trên (ví dụ "BẢNG TÍNH KHỐI LƯỢNG SAN NỀN").</summary>
        public List<string> TitleLines { get; } = new List<string>();
        public List<string> Headers { get; } = new List<string>();
        public List<XlsxRow> Rows { get; } = new List<XlsxRow>();
        /// <summary>Định dạng số theo cột (chỉ số 0), mã định dạng Excel, ví dụ "0.00", "#,##0.000".</summary>
        public Dictionary<int, string> ColumnFormats { get; } = new Dictionary<int, string>();
        /// <summary>Độ rộng cột (ký tự). Không đặt thì tự ước lượng.</summary>
        public Dictionary<int, double> ColumnWidths { get; } = new Dictionary<int, double>();

        /// <summary>Thêm dòng. Giá trị: string, số (double/int/long/decimal), bool, null.</summary>
        public XlsxRow AddRow(params object?[] values)
        {
            var row = new XlsxRow(values ?? new object?[0]);
            Rows.Add(row);
            return row;
        }
    }

    public sealed class XlsxRow
    {
        internal XlsxRow(object?[] values) { Values = values; }
        public IReadOnlyList<object?> Values { get; }
        /// <summary>In đậm (dòng tổng cộng).</summary>
        public bool Bold { get; set; }
    }
}
