using System;
using System.Collections.Generic;
using System.Linq;

namespace YFaster.Core.Export
{
    /// <summary>
    /// Bảng dữ liệu trung lập: dùng chung cho cửa sổ kết quả, xuất Excel và chèn bảng (ACAD_TABLE) vào bản vẽ.
    /// Mọi ô là chuỗi đã định dạng; Numeric đánh dấu cột số để căn phải.
    /// </summary>
    public sealed class TableData
    {
        public TableData(string title, IEnumerable<string> headers)
        {
            Title = title ?? string.Empty;
            Headers = (headers ?? throw new ArgumentNullException(nameof(headers))).ToList();
            if (Headers.Count == 0) throw new ArgumentException("Bảng cần ít nhất một cột.", nameof(headers));
        }

        public string Title { get; }
        public List<string> Headers { get; }
        public List<List<string>> Rows { get; } = new List<List<string>>();
        public HashSet<int> NumericColumns { get; } = new HashSet<int>();

        /// <summary>Vùng gộp ô trong phần dữ liệu (chỉ số hàng tính trong Rows, từ 0).</summary>
        public List<TableMerge> Merges { get; } = new List<TableMerge>();

        /// <summary>Hàng tổng (in đậm). Chỉ số trong Rows; -1 = không có.</summary>
        public int TotalRowIndex { get; set; } = -1;

        public int ColumnCount => Headers.Count;

        public List<string> AddRow(params string[] cells)
        {
            if (cells == null || cells.Length != Headers.Count)
                throw new ArgumentException("Số ô (" + (cells?.Length ?? 0) + ") khác số cột (" + Headers.Count + ").");
            var row = cells.ToList();
            Rows.Add(row);
            return row;
        }
    }

    public sealed class TableMerge
    {
        public TableMerge(int row, int col, int rowSpan, int colSpan)
        {
            if (rowSpan < 1 || colSpan < 1) throw new ArgumentOutOfRangeException(nameof(rowSpan));
            Row = row; Col = col; RowSpan = rowSpan; ColSpan = colSpan;
        }

        public int Row { get; }
        public int Col { get; }
        public int RowSpan { get; }
        public int ColSpan { get; }
    }
}
