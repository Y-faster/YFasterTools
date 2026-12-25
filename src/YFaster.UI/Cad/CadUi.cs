using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using YFaster.Core;
using YFaster.Core.Export;

namespace YFaster.UI.Cad
{
    /// <summary>Tiện ích giao diện dùng chung cho các form khối CAD.</summary>
    internal static class CadUi
    {
        /// <summary>Màu nền ô đã sửa (chưa ghi vào bản vẽ).</summary>
        public static Color ChangedBack => ThemeHelper.IsDark ? Color.FromArgb(0x6B, 0x55, 0x1E) : Color.FromArgb(0xFF, 0xF1, 0xB8);

        /// <summary>Màu chữ ô chỉ đọc.</summary>
        public static Color ReadOnlyFore => ThemeHelper.IsDark ? Color.FromArgb(0x8A, 0x92, 0x9E) : Color.FromArgb(0x9A, 0xA0, 0xA8);

        /// <summary>Hộp thoại lưu .xlsx/.csv cho một bảng. Trả đường dẫn đã lưu, null nếu hủy. Ô số (cột numericColumns) ghi thành số.</summary>
        public static string? SaveTable(IWin32Window owner, string title, string sheetName, IReadOnlyList<string> headers,
                                        IReadOnlyList<IReadOnlyList<string>> rows, ICollection<int>? numericColumns = null,
                                        IEnumerable<string>? titleLines = null)
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "Xuất bảng";
                dlg.Filter = "Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv";
                dlg.DefaultExt = "xlsx";
                dlg.AddExtension = true;
                dlg.OverwritePrompt = true;
                dlg.FileName = Core.Cad.FileNamePattern.Sanitize(title) + ".xlsx";
                if (dlg.ShowDialog(owner) != DialogResult.OK) return null;

                try
                {
                    if (string.Equals(Path.GetExtension(dlg.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
                    {
                        string? sep = CultureInfo.CurrentCulture.TextInfo.ListSeparator;
                        File.WriteAllText(dlg.FileName, TabularText.ToCsv(headers, rows, string.IsNullOrEmpty(sep) ? ',' : sep![0]),
                                          new UTF8Encoding(true));
                    }
                    else
                    {
                        // Quy ước chung: ghi .xlsx ở luồng nền có thanh tiến trình, báo xong và hỏi mở tệp.
                        return Forms.ExcelExport.SaveWithProgress(owner, dlg.FileName, () => BuildWorkbook(sheetName, headers, rows, numericColumns, titleLines),
                                                                  rows.Count + " dòng", title) ? dlg.FileName : null;
                    }
                    return dlg.FileName;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    MessageBox.Show(owner, "Không lưu được tệp (tệp đang mở trong Excel?): " + ex.Message, title,
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
            }
        }

        private static XlsxWorkbook BuildWorkbook(string sheetName, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows,
                                                  ICollection<int>? numericColumns, IEnumerable<string>? titleLines)
        {
            var wb = new XlsxWorkbook();
            var sh = wb.AddSheet(sheetName);
            if (titleLines != null) sh.TitleLines.AddRange(titleLines);
            sh.Headers.AddRange(headers);
            sh.FreezeRows = sh.TitleLines.Count + 1;
            foreach (var r in rows)
            {
                var vals = new object?[r.Count];
                for (int i = 0; i < r.Count; i++)
                {
                    vals[i] = numericColumns != null && numericColumns.Contains(i)
                              && double.TryParse(r[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                        ? (object)d : r[i];
                }
                sh.AddRow(vals);
            }
            return wb;
        }

        /// <summary>Đọc bảng từ .xlsx (sheet đầu) hoặc .csv (UTF-8, tự nhận dấu phân cách , ; hoặc tab).</summary>
        public static List<List<string>> ReadTable(string path)
        {
            if (string.Equals(Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase))
            {
                var bytes = File.ReadAllBytes(path);
                string text;
                try { text = new UTF8Encoding(false, true).GetString(bytes); }
                catch (DecoderFallbackException)
                {
                    throw new InvalidDataException("Tệp CSV không phải UTF-8 nên tiếng Việt sẽ bị lỗi. Trong Excel chọn Lưu dạng "
                                                   + "\"CSV UTF-8\" hoặc dùng tệp .xlsx.");
                }
                return ReadCsv(text);
            }
            return XlsxReader.ReadSheet(path);
        }

        /// <summary>Đọc CSV đơn giản có ngoặc kép. Dấu phân cách đoán theo dòng đầu.</summary>
        internal static List<List<string>> ReadCsv(string text)
        {
            var rows = new List<List<string>>();
            if (string.IsNullOrEmpty(text)) return rows;
            string firstLine = text.Split('\n')[0];
            char sep = firstLine.IndexOf('\t') >= 0 ? '\t' : CountOf(firstLine, ';') > CountOf(firstLine, ',') ? ';' : ',';

            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else cell.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == sep) { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\r') { }
                else if (c == '\n') { row.Add(cell.ToString()); cell.Clear(); rows.Add(row); row = new List<string>(); }
                else cell.Append(c);
            }
            if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
            if (rows.Count > 0 && rows[0].Count > 0) rows[0][0] = rows[0][0].TrimStart('﻿');
            return rows;
        }

        private static int CountOf(string s, char c)
        {
            int n = 0;
            foreach (char ch in s) if (ch == c) n++;
            return n;
        }
    }
}
