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
    /// Sheet dạng tự do (<see cref="XlsxSheet.SetCell"/>): đặt từng ô với kiểu riêng (cỡ chữ, viền từng cạnh, căn lề),
    /// gộp ô, công thức kèm giá trị tính sẵn, chiều cao dòng (để ra đúng các mẫu bảng của đơn vị).
    /// Không hỗ trợ biểu đồ, hình ảnh.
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
            _customStyles.Clear();
            _customFonts.Clear();
            _customBorders.Clear();
            foreach (var s in _sheets)
                foreach (var cell in s.FreeCells.Values)
                    RegisterStyle(cell.Style);
            foreach (var s in _sheets)
                if (s.FreeCells.Count == 0 && s.SubHeaders.Count > 0) { RegisterStyle(SubHeaderStyle); break; }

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

        // ---- Kiểu cho sheet tự do: đăng ký theo khóa, ghi sau các kiểu cố định ----
        private readonly List<string> _customStyles = new List<string>();
        private readonly List<string> _customFonts = new List<string>();
        private readonly List<string> _customBorders = new List<string>();
        private const int FixedFonts = 3, FixedBorders = 2;

        private void RegisterStyle(XlsxStyle st)
        {
            if (!string.IsNullOrEmpty(st.NumberFormat) && !_numFormats.Contains(st.NumberFormat!)) _numFormats.Add(st.NumberFormat!);
            if (!_customFonts.Contains(st.FontKey)) _customFonts.Add(st.FontKey);
            if (!_customBorders.Contains(st.BorderKey)) _customBorders.Add(st.BorderKey);
            if (!_customStyles.Contains(st.Key)) _customStyles.Add(st.Key);
        }

        /// <summary>Kiểu hàng tiêu đề phụ (<see cref="XlsxSheet.SubHeaders"/>): nghiêng, cỡ 9, căn giữa, có viền.</summary>
        private static readonly XlsxStyle SubHeaderStyle = XlsxStyle.Default.WithFont(9, false, true)
            .WithAlign(XlsxHAlign.Center, true).WithBorder(XlsxBorderStyle.Thin);

        private int CustomStyleIndex(XlsxStyle st) => StyleNumberBase + (_numFormats.Count * 2) + _customStyles.IndexOf(st.Key);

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
            sb.Append("</sheets>");
            var names = new StringBuilder();
            for (int i = 0; i < _sheets.Count; i++)
            {
                if (_sheets[i].FreeCells.Count == 0 || _sheets[i].PrintTitleRows <= 0) continue;
                names.Append("<definedName name=\"_xlnm.Print_Titles\" localSheetId=\"" + i + "\">'"
                             + Esc(_sheets[i].Name.Replace("'", "''")) + "'!$1:$" + _sheets[i].PrintTitleRows + "</definedName>");
            }
            if (names.Length > 0) sb.Append("<definedNames>").Append(names).Append("</definedNames>");
            sb.Append("</workbook>");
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
            sb.Append("<fonts count=\"" + (FixedFonts + _customFonts.Count) + "\">");
            sb.Append("<font><sz val=\"11\"/><name val=\"Times New Roman\"/></font>");
            sb.Append("<font><b/><sz val=\"11\"/><name val=\"Times New Roman\"/></font>");
            sb.Append("<font><b/><sz val=\"13\"/><name val=\"Times New Roman\"/></font>");
            foreach (string fk in _customFonts) sb.Append(XlsxStyle.FontXml(fk));
            sb.Append("</fonts>");
            sb.Append("<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>");
            sb.Append("<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFD9E1F2\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>");
            sb.Append("<borders count=\"" + (FixedBorders + _customBorders.Count) + "\"><border><left/><right/><top/><bottom/><diagonal/></border>");
            sb.Append("<border><left style=\"thin\"/><right style=\"thin\"/><top style=\"thin\"/><bottom style=\"thin\"/><diagonal/></border>");
            foreach (string bk in _customBorders) sb.Append(XlsxStyle.BorderXml(bk));
            sb.Append("</borders>");
            sb.Append("<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>");
            int count = StyleNumberBase + (_numFormats.Count * 2) + _customStyles.Count;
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
            foreach (string key in _customStyles)
            {
                var st = XlsxStyle.FromKey(key);
                int numId = string.IsNullOrEmpty(st.NumberFormat) ? 0 : 164 + _numFormats.IndexOf(st.NumberFormat!);
                int fontId = FixedFonts + _customFonts.IndexOf(st.FontKey);
                int borderId = FixedBorders + _customBorders.IndexOf(st.BorderKey);
                sb.Append("<xf numFmtId=\"" + numId + "\" fontId=\"" + fontId + "\" fillId=\"0\" borderId=\"" + borderId
                          + "\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyBorder=\"1\" applyAlignment=\"1\">"
                          + st.AlignmentXml() + "</xf>");
            }
            sb.Append("</cellXfs>");
            sb.Append("<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>");
            sb.Append("</styleSheet>");
            return sb.ToString();
        }

        private string SheetXml(XlsxSheet s)
        {
            if (s.FreeCells.Count > 0) return FreeSheetXml(s);
            var sb = new StringBuilder();
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");

            int rowNo = 0;
            int titleRows = s.TitleLines.Count + (s.TitleLines.Count > 0 ? 1 : 0);
            int headerRow = titleRows + 1 + (s.Headers.Count > 0 && s.SubHeaders.Count > 0 ? 1 : 0);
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
                if (s.SubHeaders.Count > 0)
                {
                    rowNo++;
                    int st = CustomStyleIndex(SubHeaderStyle);
                    sb.Append("<row r=\"" + rowNo + "\">");
                    for (int c = 0; c < s.Headers.Count; c++) AppendCell(sb, rowNo, c, c < s.SubHeaders.Count ? s.SubHeaders[c] ?? string.Empty : string.Empty, st, st);
                    sb.Append("</row>");
                }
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

        private string FreeSheetXml(XlsxSheet s)
        {
            var sb = new StringBuilder();
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            if (s.FitToWidth) sb.Append("<sheetPr><pageSetUpPr fitToPage=\"1\"/></sheetPr>");
            if (s.FreezeRows > 0)
            {
                sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"" + s.FreezeRows
                          + "\" topLeftCell=\"A" + (s.FreezeRows + 1) + "\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            }
            int maxCol = -1;
            foreach (var k in s.FreeCells.Keys) if (k.Col > maxCol) maxCol = k.Col;
            if (maxCol >= 0)
            {
                sb.Append("<cols>");
                for (int c = 0; c <= maxCol; c++)
                {
                    double w = s.ColumnWidths.TryGetValue(c, out var cw) ? cw : 9.14;
                    sb.Append("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + F(w) + "\" customWidth=\"1\"/>");
                }
                sb.Append("</cols>");
            }
            sb.Append("<sheetData>");
            var keys = new List<XlsxCellRef>(s.FreeCells.Keys);
            keys.Sort((a, b) => a.Row != b.Row ? a.Row.CompareTo(b.Row) : a.Col.CompareTo(b.Col));
            int current = -1;
            foreach (var k in keys)
            {
                if (k.Row != current)
                {
                    if (current >= 0) sb.Append("</row>");
                    current = k.Row;
                    sb.Append("<row r=\"" + (k.Row + 1) + "\"");
                    if (s.RowHeights.TryGetValue(k.Row, out double h)) sb.Append(" ht=\"" + F(h) + "\" customHeight=\"1\"");
                    sb.Append(">");
                }
                var cell = s.FreeCells[k];
                int style = CustomStyleIndex(cell.Style);
                if (!string.IsNullOrEmpty(cell.Formula))
                {
                    string r = ColumnName(k.Col) + (k.Row + 1).ToString(CultureInfo.InvariantCulture);
                    sb.Append("<c r=\"" + r + "\" s=\"" + style + "\"><f>" + Esc(cell.Formula!.TrimStart('=')) + "</f>");
                    if (cell.Value is double dv && !double.IsNaN(dv) && !double.IsInfinity(dv))
                        sb.Append("<v>" + dv.ToString("R", CultureInfo.InvariantCulture) + "</v>");
                    sb.Append("</c>");
                }
                else
                {
                    AppendCell(sb, k.Row + 1, k.Col, cell.Value, style, style);
                }
            }
            if (current >= 0) sb.Append("</row>");
            sb.Append("</sheetData>");
            if (s.Merges.Count > 0)
            {
                sb.Append("<mergeCells count=\"" + s.Merges.Count + "\">");
                foreach (string m in s.Merges) sb.Append("<mergeCell ref=\"" + m + "\"/>");
                sb.Append("</mergeCells>");
            }
            sb.Append("<pageMargins left=\"0.5\" right=\"0.5\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/>");
            if (s.Landscape || s.FitToWidth)
                sb.Append("<pageSetup paperSize=\"9\" orientation=\"" + (s.Landscape ? "landscape" : "portrait") + "\""
                          + (s.FitToWidth ? " fitToWidth=\"1\" fitToHeight=\"0\"" : "") + "/>");
            if (s.PrintTitleRows > 0)
                sb.Append("<headerFooter><oddFooter>&amp;CTrang &amp;P/&amp;N</oddFooter></headerFooter>");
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
        /// <summary>Hàng tiêu đề phụ ngay dưới <see cref="Headers"/> (ví dụ tên thuộc tính gốc tiếng Anh); rỗng = không có. Ô rỗng để trống.</summary>
        public List<string> SubHeaders { get; } = new List<string>();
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

        // ---------- Sheet tự do (khi có ô đặt bằng SetCell thì TitleLines/Headers/Rows bị bỏ qua) ----------

        internal Dictionary<XlsxCellRef, XlsxCell> FreeCells { get; } = new Dictionary<XlsxCellRef, XlsxCell>();
        internal List<string> Merges { get; } = new List<string>();
        /// <summary>Chiều cao dòng (point), chỉ số dòng từ 0. Dùng cho sheet tự do.</summary>
        public Dictionary<int, double> RowHeights { get; } = new Dictionary<int, double>();
        /// <summary>Số dòng cố định khi cuộn (sheet tự do).</summary>
        public int FreezeRows { get; set; }
        /// <summary>In khổ A4 ngang (sheet tự do).</summary>
        public bool Landscape { get; set; }
        /// <summary>In vừa 1 trang theo chiều ngang (sheet tự do).</summary>
        public bool FitToWidth { get; set; }
        /// <summary>Số dòng đầu lặp lại khi in (sheet tự do); cũng thêm số trang ở chân trang.</summary>
        public int PrintTitleRows { get; set; }

        /// <summary>Đặt giá trị ô (dòng, cột từ 0) với kiểu riêng.</summary>
        public void SetCell(int row, int col, object? value, XlsxStyle style)
        {
            if (row < 0 || col < 0) throw new ArgumentOutOfRangeException(row < 0 ? nameof(row) : nameof(col));
            FreeCells[new XlsxCellRef(row, col)] = new XlsxCell { Value = value, Style = style ?? throw new ArgumentNullException(nameof(style)) };
        }

        /// <summary>Đặt công thức (ví dụ "=SUM(M5:M97)") kèm giá trị tính sẵn để trình đọc không tính lại vẫn thấy số.</summary>
        public void SetFormula(int row, int col, string formula, double? cachedValue, XlsxStyle style)
        {
            if (string.IsNullOrWhiteSpace(formula)) throw new ArgumentException("Công thức rỗng.", nameof(formula));
            FreeCells[new XlsxCellRef(row, col)] = new XlsxCell { Formula = formula, Value = cachedValue, Style = style ?? throw new ArgumentNullException(nameof(style)) };
        }

        /// <summary>Gộp vùng ô; mọi ô trong vùng được đặt cùng kiểu (để viền hiện đủ), giá trị ở ô trên trái.</summary>
        public void Merge(int row1, int col1, int row2, int col2, object? value, XlsxStyle style)
        {
            if (row2 < row1 || col2 < col1) throw new ArgumentException("Vùng gộp không hợp lệ.");
            for (int r = row1; r <= row2; r++)
                for (int c = col1; c <= col2; c++)
                    SetCell(r, c, r == row1 && c == col1 ? value : null, style);
            if (row2 > row1 || col2 > col1)
                Merges.Add(XlsxWorkbook.ColumnName(col1) + (row1 + 1).ToString(CultureInfo.InvariantCulture) + ":"
                           + XlsxWorkbook.ColumnName(col2) + (row2 + 1).ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>Đọc lại ô đã đặt (phục vụ kiểm thử). Null nếu chưa đặt.</summary>
        public object? GetValue(int row, int col) => FreeCells.TryGetValue(new XlsxCellRef(row, col), out var c) ? c.Value : null;

        /// <summary>Công thức đã đặt tại ô, null nếu không có.</summary>
        public string? GetFormula(int row, int col) => FreeCells.TryGetValue(new XlsxCellRef(row, col), out var c) ? c.Formula : null;

        /// <summary>Các vùng gộp dạng "A1:T1".</summary>
        public IReadOnlyList<string> MergedRanges => Merges;
    }

    internal struct XlsxCellRef : IEquatable<XlsxCellRef>
    {
        public XlsxCellRef(int row, int col) { Row = row; Col = col; }
        public int Row { get; }
        public int Col { get; }
        public bool Equals(XlsxCellRef other) => Row == other.Row && Col == other.Col;
        public override bool Equals(object? obj) => obj is XlsxCellRef o && Equals(o);
        public override int GetHashCode() => (Row * 16411) ^ Col;
    }

    internal sealed class XlsxCell
    {
        public object? Value { get; set; }
        public string? Formula { get; set; }
        public XlsxStyle Style { get; set; } = XlsxStyle.Default;
    }

    public enum XlsxBorderStyle { None = 0, Thin = 1, Dotted = 2, Medium = 3 }

    public enum XlsxHAlign { General = 0, Left = 1, Center = 2, Right = 3 }

    /// <summary>Kiểu ô cho sheet tự do (bất biến; tạo bằng with-style qua các phương thức With...).</summary>
    public sealed class XlsxStyle
    {
        public static readonly XlsxStyle Default = new XlsxStyle();

        public string FontName { get; private set; } = "Times New Roman";
        public double FontSize { get; private set; } = 11;
        public bool Bold { get; private set; }
        public bool Italic { get; private set; }
        public XlsxHAlign HAlign { get; private set; } = XlsxHAlign.General;
        public bool VCenter { get; private set; } = true;
        public bool Wrap { get; private set; }
        public string? NumberFormat { get; private set; }
        public XlsxBorderStyle Left { get; private set; }
        public XlsxBorderStyle Right { get; private set; }
        public XlsxBorderStyle Top { get; private set; }
        public XlsxBorderStyle Bottom { get; private set; }

        private XlsxStyle Clone() => (XlsxStyle)MemberwiseClone();

        public XlsxStyle WithFont(double size, bool bold = false, bool italic = false)
        { var s = Clone(); s.FontSize = size; s.Bold = bold; s.Italic = italic; return s; }
        public XlsxStyle WithBold(bool bold = true) { var s = Clone(); s.Bold = bold; return s; }
        public XlsxStyle WithAlign(XlsxHAlign h, bool wrap = false) { var s = Clone(); s.HAlign = h; s.Wrap = wrap; return s; }
        public XlsxStyle WithFormat(string? format) { var s = Clone(); s.NumberFormat = string.IsNullOrEmpty(format) ? null : format; return s; }
        public XlsxStyle WithBorder(XlsxBorderStyle all) => WithBorder(all, all, all, all);
        public XlsxStyle WithBorder(XlsxBorderStyle left, XlsxBorderStyle right, XlsxBorderStyle top, XlsxBorderStyle bottom)
        { var s = Clone(); s.Left = left; s.Right = right; s.Top = top; s.Bottom = bottom; return s; }

        internal string FontKey => FontName + "|" + F(FontSize) + "|" + (Bold ? "b" : "") + (Italic ? "i" : "");
        internal string BorderKey => ((int)Left) + "," + ((int)Right) + "," + ((int)Top) + "," + ((int)Bottom);
        internal string Key => FontKey + "#" + BorderKey + "#" + ((int)HAlign) + (VCenter ? "c" : "") + (Wrap ? "w" : "") + "#" + (NumberFormat ?? string.Empty);

        internal static XlsxStyle FromKey(string key)
        {
            string[] parts = key.Split(new[] { '#' }, 4);
            string[] f = parts[0].Split('|');
            string[] b = parts[1].Split(',');
            string al = parts[2];
            return new XlsxStyle
            {
                FontName = f[0],
                FontSize = double.Parse(f[1], CultureInfo.InvariantCulture),
                Bold = f[2].Contains("b"),
                Italic = f[2].Contains("i"),
                Left = (XlsxBorderStyle)int.Parse(b[0], CultureInfo.InvariantCulture),
                Right = (XlsxBorderStyle)int.Parse(b[1], CultureInfo.InvariantCulture),
                Top = (XlsxBorderStyle)int.Parse(b[2], CultureInfo.InvariantCulture),
                Bottom = (XlsxBorderStyle)int.Parse(b[3], CultureInfo.InvariantCulture),
                HAlign = (XlsxHAlign)(al[0] - '0'),
                VCenter = al.IndexOf('c') > 0,
                Wrap = al.IndexOf('w') > 0,
                NumberFormat = parts[3].Length == 0 ? null : parts[3],
            };
        }

        internal static string FontXml(string fontKey)
        {
            string[] f = fontKey.Split('|');
            return "<font>" + (f[2].Contains("b") ? "<b/>" : "") + (f[2].Contains("i") ? "<i/>" : "")
                   + "<sz val=\"" + f[1] + "\"/><name val=\"" + XlsxWorkbook.Esc(f[0]) + "\"/></font>";
        }

        internal static string BorderXml(string borderKey)
        {
            string[] b = borderKey.Split(',');
            string Side(string tag, string v)
            {
                switch (v)
                {
                    case "1": return "<" + tag + " style=\"thin\"><color indexed=\"64\"/></" + tag + ">";
                    case "2": return "<" + tag + " style=\"dotted\"><color indexed=\"64\"/></" + tag + ">";
                    case "3": return "<" + tag + " style=\"medium\"><color indexed=\"64\"/></" + tag + ">";
                    default: return "<" + tag + "/>";
                }
            }
            return "<border>" + Side("left", b[0]) + Side("right", b[1]) + Side("top", b[2]) + Side("bottom", b[3]) + "<diagonal/></border>";
        }

        internal string AlignmentXml()
        {
            string h = HAlign == XlsxHAlign.Left ? "left" : HAlign == XlsxHAlign.Center ? "center" : HAlign == XlsxHAlign.Right ? "right" : null!;
            return "<alignment" + (h != null ? " horizontal=\"" + h + "\"" : "") + (VCenter ? " vertical=\"center\"" : "")
                   + (Wrap ? " wrapText=\"1\"" : "") + "/>";
        }

        private static string F(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public sealed class XlsxRow
    {
        internal XlsxRow(object?[] values) { Values = values; }
        public IReadOnlyList<object?> Values { get; }
        /// <summary>In đậm (dòng tổng cộng).</summary>
        public bool Bold { get; set; }
    }
}
