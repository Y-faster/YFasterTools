using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using YFaster.Core;

namespace YFaster.UI.Controls
{
    /// <summary>
    /// Bảng kết quả chỉ đọc dùng chung (DataGridView chế độ ảo, chịu được hàng chục nghìn dòng).
    /// Ctrl+C sao chép toàn bộ bảng dạng TSV có tiêu đề để dán vào Excel; double-click/Enter phát <see cref="RowActivated"/>.
    /// </summary>
    public partial class ResultGrid : UserControl
    {
        private static readonly IReadOnlyList<string> NoHeaders = new string[0];
        private static readonly IReadOnlyList<IReadOnlyList<string>> NoRows = new IReadOnlyList<string>[0];

        private IReadOnlyList<string> _headers = NoHeaders;
        private IReadOnlyList<IReadOnlyList<string>> _rows = NoRows;

        public ResultGrid()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Người dùng kích hoạt một dòng (double-click hoặc Enter). Tham số là chỉ số dòng trong dữ liệu đã truyền vào
        /// <see cref="SetData"/> — dùng để zoom tới đối tượng tương ứng.
        /// </summary>
        public event Action<int>? RowActivated;

        /// <summary>Tiêu đề cột hiện tại.</summary>
        public IReadOnlyList<string> Headers => _headers;

        /// <summary>Dữ liệu dòng hiện tại (đúng thứ tự đã truyền vào).</summary>
        public IReadOnlyList<IReadOnlyList<string>> Rows => _rows;

        /// <summary>Số dòng dữ liệu.</summary>
        public int RowCount => _rows.Count;

        /// <summary>Chỉ số dòng đang chọn, -1 nếu không có.</summary>
        public int SelectedRowIndex => grid.CurrentCell != null ? grid.CurrentCell.RowIndex : -1;

        /// <summary>Nạp dữ liệu. Dòng thiếu ô hiển thị rỗng; dòng thừa ô sinh thêm cột "Cột n".</summary>
        public void SetData(IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows)
        {
            _headers = headers ?? NoHeaders;
            _rows = rows ?? NoRows;

            int colCount = _headers.Count;
            foreach (var r in _rows)
            {
                if (r != null && r.Count > colCount) colCount = r.Count;
            }

            grid.SuspendLayout();
            try
            {
                grid.RowCount = 0;
                grid.Columns.Clear();
                for (int i = 0; i < colCount; i++)
                {
                    string h = i < _headers.Count ? _headers[i] : string.Empty;
                    var col = new DataGridViewTextBoxColumn
                    {
                        Name = "c" + i,
                        HeaderText = string.IsNullOrWhiteSpace(h) ? "Cột " + (i + 1) : h,
                        SortMode = DataGridViewColumnSortMode.NotSortable, // không sắp xếp để chỉ số dòng khớp dữ liệu
                        ReadOnly = true,
                    };
                    grid.Columns.Add(col);
                }
                grid.RowCount = _rows.Count;
            }
            finally
            {
                grid.ResumeLayout();
            }
        }

        /// <summary>
        /// Đặt bề rộng cột <paramref name="index"/> vừa chữ dài nhất (tiêu đề và mọi dòng, không chỉ các dòng đang hiện), tối đa <paramref name="maxWidth"/> px.
        /// Gọi sau <see cref="SetData"/>.
        /// </summary>
        public void FitColumn(int index, int maxWidth = 400)
        {
            if (index < 0 || index >= grid.Columns.Count) return;
            var font = grid.DefaultCellStyle.Font ?? grid.Font ?? Font;
            int w = TextRenderer.MeasureText(grid.Columns[index].HeaderText ?? string.Empty, grid.ColumnHeadersDefaultCellStyle.Font ?? font).Width;
            foreach (var r in _rows)
                if (r != null && index < r.Count && !string.IsNullOrEmpty(r[index]))
                    w = Math.Max(w, TextRenderer.MeasureText(r[index], font).Width);
            var c = grid.Columns[index];
            c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            c.Width = Math.Min(maxWidth, w + 16);
        }

        /// <summary>Sao chép toàn bộ bảng (có tiêu đề) dạng TSV vào Clipboard — dán thẳng vào Excel.</summary>
        /// <exception cref="System.Runtime.InteropServices.ExternalException">Clipboard đang bị chương trình khác giữ.</exception>
        public void CopyToClipboard()
        {
            string tsv = TabularText.ToTsv(_headers, _rows);
            // Thử lại vài lần vì Clipboard có thể đang bị chương trình khác khóa tạm thời.
            Clipboard.SetDataObject(tsv, true, 5, 100);
        }

        /// <summary>
        /// Ghi bảng ra CSV, mã hóa UTF-8 có BOM để Excel đọc đúng tiếng Việt.
        /// Dấu phân cách theo vùng của Windows (vi-VN thường là ';') để Excel nhấp đúp mở ra đúng cột.
        /// </summary>
        public void ExportCsv(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Đường dẫn tệp rỗng.", nameof(path));
            File.WriteAllText(path, TabularText.ToCsv(_headers, _rows, CsvSeparator()), new UTF8Encoding(true));
        }

        /// <summary>Ký tự đầu của ListSeparator theo vùng hiện hành; rỗng thì dùng ','.</summary>
        private static char CsvSeparator()
        {
            string? sep = CultureInfo.CurrentCulture.TextInfo.ListSeparator;
            return string.IsNullOrEmpty(sep) ? ',' : sep![0];
        }

        /// <summary>Ctrl+C và Enter xử lý trước khi DataGridView kịp dùng phím.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.C) || keyData == (Keys.Control | Keys.Insert))
            {
                try
                {
                    CopyToClipboard();
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    // Clipboard bận: bỏ qua, người dùng có thể bấm lại.
                }
                return true;
            }

            if (keyData == Keys.Enter && grid.Focused)
            {
                int i = SelectedRowIndex;
                if (i >= 0)
                {
                    RaiseRowActivated(i);
                    return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void RaiseRowActivated(int rowIndex)
        {
            if (rowIndex >= 0 && rowIndex < _rows.Count) RowActivated?.Invoke(rowIndex);
        }

        private void grid_CellValueNeeded(object? sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _rows.Count) return;
            var r = _rows[e.RowIndex];
            e.Value = r != null && e.ColumnIndex < r.Count ? r[e.ColumnIndex] : string.Empty;
        }

        private void grid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            // RowIndex = -1 là double-click vào tiêu đề cột: bỏ qua.
            if (e.RowIndex >= 0) RaiseRowActivated(e.RowIndex);
        }
    }
}
