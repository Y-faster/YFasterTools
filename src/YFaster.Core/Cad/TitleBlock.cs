using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace YFaster.Core.Cad
{
    [Description("Tham số đọc khung tên (YT_KHUNGTEN).")]
    public sealed class TitleBlockReadInput
    {
        [Description("Mẫu tên block khung tên (ký tự đại diện * ?, ngăn bằng dấu phẩy). Rỗng = mọi block có thuộc tính sửa được.")]
        public string NameFilter { get; set; } = string.Empty;
        [Description("Đọc cả khung tên trong Model Space. Mặc định true.")]
        public bool IncludeModel { get; set; } = true;
        [Description("Đọc khung tên trong các layout giấy. Mặc định true.")]
        public bool IncludeLayouts { get; set; } = true;
        [Description("Mẫu ô chữ (khung XREF/block + chữ gõ đè lên ô). Null = lấy theo cài đặt (YT_KHUNGTEN_MAU).")]
        public List<TextFrameTemplate>? TextTemplates { get; set; }
    }

    [Description("Một khung tên (một tờ).")]
    public sealed class TitleBlockSheet
    {
        public string Handle { get; set; } = string.Empty;
        [Description("Tên hiệu lực của block khung tên.")]
        public string BlockName { get; set; } = string.Empty;
        [Description("\"Model\" hoặc tên layout giấy.")]
        public string Space { get; set; } = "Model";
        [Description("Thứ tự tab của layout (Model = 0).")]
        public int TabOrder { get; set; }
        [Description("Khung bao trong không gian chứa nó (đơn vị bản vẽ).")]
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }
        [Description("Thuộc tính theo thứ tự trong block.")]
        public List<AttributeValue> Attributes { get; set; } = new List<AttributeValue>();
        [Description("Thẻ không sửa được (thuộc tính hằng/khóa).")]
        public List<string> LockedTags { get; set; } = new List<string>();
        [Description("Thẻ lấy từ chữ TEXT/MTEXT gõ đè lên ô của khung (mẫu ô chữ), không phải thuộc tính.")]
        public List<string> TextFields { get; set; } = new List<string>();

        public Box2 Bounds => new Box2(MinX, MinY, MaxX, MaxY);
    }

    [Description("Kết quả đọc khung tên.")]
    public sealed class TitleBlockReadResult
    {
        [Description("Các khung tên theo thứ tự tờ: theo tab layout, trong Model theo hàng trên → dưới, trái → phải.")]
        public List<TitleBlockSheet> Sheets { get; set; } = new List<TitleBlockSheet>();
        [Description("Tên các block khung tên tìm thấy.")]
        public List<string> BlockNames { get; set; } = new List<string>();
    }

    [Description("Một thay đổi giá trị thuộc tính.")]
    public sealed class AttributeChange
    {
        public AttributeChange() { }
        public AttributeChange(string handle, string tag, string value) { Handle = handle; Tag = tag; Value = value; }

        [Description("Handle block reference khung tên.")]
        public string Handle { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    [Description("Tham số ghi thuộc tính khung tên.")]
    public sealed class TitleBlockWriteInput
    {
        public List<AttributeChange> Changes { get; set; } = new List<AttributeChange>();
    }

    [Description("Kết quả ghi thuộc tính khung tên.")]
    public sealed class TitleBlockWriteResult
    {
        [Description("Số thuộc tính đã ghi.")]
        public int Updated { get; set; }
        [Description("Số khung tên có thay đổi.")]
        public int Sheets { get; set; }
        [Description("Thay đổi không áp được (handle không tồn tại, thẻ không có hoặc bị khóa), dạng \"handle:TAG lý do\".")]
        public List<string> Skipped { get; set; } = new List<string>();
        [Description("Các thay đổi không áp được (để giao diện giữ trạng thái chưa ghi).")]
        public List<AttributeChange> SkippedChanges { get; set; } = new List<AttributeChange>();
    }

    /// <summary>Báo cáo nhập bảng (Excel/CSV) vào <see cref="TitleBlockTable"/>.</summary>
    public sealed class TitleBlockImportReport
    {
        public int Updated { get; set; }
        public int Unchanged { get; set; }
        public List<string> UnknownHandles { get; } = new List<string>();
        public List<string> UnknownTags { get; } = new List<string>();
        public int LockedSkipped { get; set; }
        public bool HandleColumnMissing { get; set; }
    }

    /// <summary>
    /// Bảng khung tên sửa được: dòng = tờ, cột = thẻ thuộc tính (hợp các thẻ của mọi khung, giữ thứ tự xuất hiện).
    /// Giữ giá trị gốc để biết ô đã sửa và sinh danh sách thay đổi. Không phụ thuộc AutoCAD (form và test dùng chung).
    /// </summary>
    public sealed class TitleBlockTable
    {
        public const string HandleHeader = "Handle";
        public const string SpaceHeader = "Không gian";
        public const string BlockHeader = "Block";
        /// <summary>Số cột cố định đứng trước các cột thẻ khi xuất bảng.</summary>
        public const int FixedColumns = 3;

        private readonly List<Row> _rows;

        public TitleBlockTable(IEnumerable<TitleBlockSheet> sheets)
        {
            if (sheets == null) throw new ArgumentNullException(nameof(sheets));
            var list = sheets.Where(s => s != null).ToList();
            var tags = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in list)
                foreach (var a in s.Attributes)
                    if (!string.IsNullOrEmpty(a.Tag) && seen.Add(a.Tag)) tags.Add(a.Tag);
            Tags = tags;
            _rows = list.Select(s => new Row(s)).ToList();
        }

        public IReadOnlyList<string> Tags { get; }
        public int RowCount => _rows.Count;
        public TitleBlockSheet Sheet(int row) => _rows[row].Sheet;

        /// <summary>Giá trị hiện tại; null nếu khung tên không có thẻ này.</summary>
        public string? Get(int row, string tag) => _rows[row].Current.TryGetValue(tag, out var v) ? v : null;

        public string? Original(int row, string tag) => _rows[row].Original.TryGetValue(tag, out var v) ? v : null;

        /// <summary>Ô không sửa được: khung tên không có thẻ hoặc thẻ bị khóa.</summary>
        public bool IsReadOnly(int row, string tag) =>
            !_rows[row].Current.ContainsKey(tag) || _rows[row].Locked.Contains(tag);

        public bool IsChanged(int row, string tag) =>
            _rows[row].Current.TryGetValue(tag, out var v) && !string.Equals(v, Original(row, tag), StringComparison.Ordinal);

        /// <summary>Đặt giá trị. Trả false nếu ô chỉ đọc (không đổi gì).</summary>
        public bool Set(int row, string tag, string? value)
        {
            if (IsReadOnly(row, tag)) return false;
            _rows[row].Current[tag] = value ?? string.Empty;
            return true;
        }

        /// <summary>Số ô đã sửa so với bản vẽ.</summary>
        public int ChangedCount => Changes().Count;

        /// <summary>Danh sách thay đổi so với giá trị gốc (thứ tự dòng, rồi thứ tự thẻ).</summary>
        public List<AttributeChange> Changes()
        {
            var list = new List<AttributeChange>();
            for (int r = 0; r < _rows.Count; r++)
                foreach (var tag in Tags)
                    if (IsChanged(r, tag)) list.Add(new AttributeChange(_rows[r].Sheet.Handle, tag, Get(r, tag) ?? string.Empty));
            return list;
        }

        /// <summary>Coi giá trị hiện tại là gốc (sau khi đã ghi vào bản vẽ thành công).</summary>
        public void AcceptChanges() => AcceptChanges(null);

        /// <summary>Như <see cref="AcceptChanges()"/> nhưng giữ trạng thái "đã sửa" cho các ô ghi không thành công.</summary>
        public void AcceptChanges(IEnumerable<AttributeChange>? notApplied)
        {
            var skip = new HashSet<string>((notApplied ?? Enumerable.Empty<AttributeChange>())
                                           .Select(c => (c.Handle ?? string.Empty) + "\n" + (c.Tag ?? string.Empty)),
                                           StringComparer.OrdinalIgnoreCase);
            foreach (var r in _rows)
                foreach (var kv in r.Current)
                    if (!skip.Contains(r.Sheet.Handle + "\n" + kv.Key)) r.Original[kv.Key] = kv.Value;
        }

        /// <summary>Bỏ mọi sửa đổi, trở về giá trị gốc.</summary>
        public void RejectChanges()
        {
            foreach (var r in _rows)
                foreach (var kv in r.Original) r.Current[kv.Key] = kv.Value;
        }

        /// <summary>
        /// Đánh số tờ cho các dòng (theo thứ tự truyền vào). Định dạng kiểu string.Format: {0} = số tờ, {1} = tổng số tờ.
        /// Tổng số tờ = <paramref name="total"/>; bỏ trống = max(số dòng đánh số + start − 1, số khung tên có thẻ này trong bảng),
        /// để khi chỉ đánh số vài tờ đang chọn, {1} vẫn là tổng số tờ của bộ bản vẽ. Dòng có thẻ chỉ đọc bị bỏ qua.
        /// </summary>
        /// <returns>Số ô đã đặt.</returns>
        public int Number(IEnumerable<int> rows, string tag, string format, int start = 1, int? total = null)
        {
            if (string.IsNullOrWhiteSpace(tag)) throw new ArgumentException("Chưa chọn thẻ đánh số.", nameof(tag));
            var targets = (rows ?? Enumerable.Empty<int>()).Where(r => r >= 0 && r < _rows.Count && !IsReadOnly(r, tag)).ToList();
            int all = Enumerable.Range(0, _rows.Count).Count(r => !IsReadOnly(r, tag));
            int tot = total ?? Math.Max(targets.Count + start - 1, all);
            string fmt = string.IsNullOrWhiteSpace(format) ? "{0}" : format;
            int n = start, done = 0;
            foreach (int r in targets)
            {
                Set(r, tag, FormatNumber(fmt, n, tot));
                n++;
                done++;
            }
            return done;
        }

        /// <summary>Định dạng số tờ; mẫu sai cú pháp → ném FormatException có thông điệp tiếng Việt.</summary>
        public static string FormatNumber(string format, int number, int total)
        {
            try
            {
                return string.Format(CultureInfo.InvariantCulture, format, number, total);
            }
            catch (FormatException)
            {
                throw new FormatException("Mẫu số tờ không hợp lệ: \"" + format + "\". Ví dụ đúng: {0:00}/{1:00} hoặc TỜ {0}.");
            }
        }

        /// <summary>Chép giá trị dòng đầu tiên xuống các dòng còn lại (cùng thẻ). Trả số ô đã đặt.</summary>
        public int FillDown(IList<int> rows, string tag)
        {
            if (rows == null || rows.Count < 2) return 0;
            var ordered = rows.Where(r => r >= 0 && r < _rows.Count).Distinct().OrderBy(r => r).ToList();
            if (ordered.Count < 2) return 0;
            string? value = Get(ordered[0], tag);
            if (value == null) return 0;
            int done = 0;
            foreach (int r in ordered.Skip(1))
                if (Set(r, tag, value)) done++;
            return done;
        }

        /// <summary>Tiêu đề bảng xuất: Handle, Không gian, Block, rồi các thẻ.</summary>
        public List<string> ExportHeaders()
        {
            var h = new List<string> { HandleHeader, SpaceHeader, BlockHeader };
            h.AddRange(Tags);
            return h;
        }

        /// <summary>Dòng bảng xuất (giá trị hiện tại; ô không có thẻ để trống).</summary>
        public List<List<string>> ExportRows()
        {
            var list = new List<List<string>>(_rows.Count);
            for (int r = 0; r < _rows.Count; r++)
            {
                var s = _rows[r].Sheet;
                var row = new List<string> { s.Handle, s.Space, s.BlockName };
                foreach (var t in Tags) row.Add(Get(r, t) ?? string.Empty);
                list.Add(row);
            }
            return list;
        }

        /// <summary>
        /// Nhập bảng đã sửa ngoài Excel. Khóa = cột "Handle" (không phân biệt hoa thường). Cột "Không gian", "Block" bị bỏ qua.
        /// Chỉ cập nhật ô có giá trị khác; ô chỉ đọc bị bỏ qua và đếm vào LockedSkipped.
        /// </summary>
        public TitleBlockImportReport Import(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string?>> rows)
        {
            var report = new TitleBlockImportReport();
            if (headers == null || rows == null) { report.HandleColumnMissing = true; return report; }

            int handleCol = IndexOf(headers, HandleHeader);
            if (handleCol < 0) { report.HandleColumnMissing = true; return report; }

            var tagCols = new List<KeyValuePair<int, string>>();
            for (int c = 0; c < headers.Count; c++)
            {
                string h = (headers[c] ?? string.Empty).Trim();
                if (c == handleCol || h.Length == 0
                    || string.Equals(h, SpaceHeader, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(h, BlockHeader, StringComparison.OrdinalIgnoreCase)) continue;
                string? tag = Tags.FirstOrDefault(t => string.Equals(t, h, StringComparison.OrdinalIgnoreCase));
                if (tag == null) report.UnknownTags.Add(h);
                else tagCols.Add(new KeyValuePair<int, string>(c, tag));
            }

            var byHandle = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int r = 0; r < _rows.Count; r++) byHandle[_rows[r].Sheet.Handle] = r;

            foreach (var row in rows)
            {
                if (row == null || handleCol >= row.Count) continue;
                string handle = (row[handleCol] ?? string.Empty).Trim();
                if (handle.Length == 0) continue;
                if (!byHandle.TryGetValue(handle, out int r)) { report.UnknownHandles.Add(handle); continue; }
                foreach (var tc in tagCols)
                {
                    string value = tc.Key < row.Count ? (row[tc.Key] ?? string.Empty) : string.Empty;
                    string? cur = Get(r, tc.Value);
                    if (cur == null) continue; // khung này không có thẻ: bỏ qua lặng lẽ
                    if (string.Equals(cur, value, StringComparison.Ordinal)) { report.Unchanged++; continue; }
                    if (Set(r, tc.Value, value)) report.Updated++;
                    else report.LockedSkipped++;
                }
            }
            return report;
        }

        private static int IndexOf(IReadOnlyList<string> headers, string name)
        {
            for (int i = 0; i < headers.Count; i++)
                if (string.Equals((headers[i] ?? string.Empty).Trim(), name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        /// <summary>Sắp khung tên theo thứ tự tờ: TabOrder, trong cùng không gian theo hàng (trên → dưới, trái → phải).</summary>
        public static List<TitleBlockSheet> OrderSheets(IEnumerable<TitleBlockSheet> sheets, SheetOrder order = SheetOrder.Rows)
        {
            var result = new List<TitleBlockSheet>();
            foreach (var g in sheets.GroupBy(s => new { s.TabOrder, s.Space }).OrderBy(g => g.Key.TabOrder)
                         .ThenBy(g => g.Key.Space, StringComparer.OrdinalIgnoreCase))
            {
                var items = g.ToList();
                foreach (int i in SheetSorter.Sort(items.Select(s => s.Bounds).ToList(), order)) result.Add(items[i]);
            }
            return result;
        }

        private sealed class Row
        {
            public Row(TitleBlockSheet sheet)
            {
                Sheet = sheet;
                Original = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var a in sheet.Attributes)
                {
                    if (string.IsNullOrEmpty(a.Tag) || Original.ContainsKey(a.Tag)) continue; // thẻ trùng: lấy cái đầu
                    Original[a.Tag] = a.Value ?? string.Empty;
                    Current[a.Tag] = a.Value ?? string.Empty;
                }
                Locked = new HashSet<string>(sheet.LockedTags ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            }

            public TitleBlockSheet Sheet { get; }
            public Dictionary<string, string> Original { get; }
            public Dictionary<string, string> Current { get; }
            public HashSet<string> Locked { get; }
        }
    }
}
