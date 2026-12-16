using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.Cad;

namespace YFaster.UI.Cad
{
    /// <summary>
    /// YT_KHUNGTEN: bảng khung tên sửa được. Dòng = tờ, cột = thẻ thuộc tính. Ô đã sửa tô màu cho đến khi ghi vào bản vẽ.
    /// Form không tham chiếu AutoCAD: việc ghi do <see cref="ApplyChanges"/> (phía AutoCAD gán) thực hiện.
    /// </summary>
    public partial class TitleBlockForm : YFaster.UI.Forms.YTFormBase
    {
        private const string AllBlocks = "(tất cả)";
        private const int FixedCols = 3; // #, Không gian, Block
        private readonly TitleBlockTable _table = new TitleBlockTable(new TitleBlockSheet[0]);
        private readonly string _drawingName = string.Empty;
        private bool _loading;

        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public TitleBlockForm()
        {
            InitializeComponent();
        }

        /// <param name="sheets">Khung tên theo thứ tự tờ.</param>
        /// <param name="drawingName">Tên bản vẽ (tên tệp xuất gợi ý).</param>
        /// <param name="numberFormat">Mẫu số tờ mặc định, ví dụ {0:00}/{1:00}.</param>
        public TitleBlockForm(IReadOnlyList<TitleBlockSheet> sheets, string drawingName, string numberFormat) : this()
        {
            _table = new TitleBlockTable(sheets ?? new TitleBlockSheet[0]);
            _drawingName = drawingName ?? string.Empty;
            txtFormat.Text = string.IsNullOrWhiteSpace(numberFormat) ? "{0:00}/{1:00}" : numberFormat;
            lblStatus.Text = string.Empty;

            cboBlock.Items.Add(AllBlocks);
            foreach (var n in _table.Tags.Count == 0 ? new string[0] : BlockNames()) cboBlock.Items.Add(n);
            cboBlock.SelectedIndex = cboBlock.Items.Count == 2 ? 1 : 0;

            foreach (var t in _table.Tags) cboTag.Items.Add(t);
            int guess = _table.Tags.ToList().FindIndex(t => t.IndexOf("TO", StringComparison.OrdinalIgnoreCase) >= 0
                                                           || t.IndexOf("SHEET", StringComparison.OrdinalIgnoreCase) >= 0);
            if (cboTag.Items.Count > 0) cboTag.SelectedIndex = guess >= 0 ? guess : 0;

            BuildColumns();
            FillRows();
        }

        /// <summary>
        /// Ghi thay đổi vào bản vẽ (phía AutoCAD gán). Ném ngoại lệ nếu lỗi. Null = nút Ghi bị ẩn (chế độ xem).
        /// </summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Func<List<AttributeChange>, TitleBlockWriteResult>? ApplyChanges { get; set; }

        /// <summary>Bảng dữ liệu (để kiểm thử/tích hợp).</summary>
        public TitleBlockTable Table => _table;

        private IEnumerable<string> BlockNames() =>
            Enumerable.Range(0, _table.RowCount).Select(r => _table.Sheet(r).BlockName).Distinct(StringComparer.OrdinalIgnoreCase);

        private string? BlockFilter => cboBlock.SelectedIndex > 0 ? cboBlock.SelectedItem?.ToString() : null;

        private void BuildColumns()
        {
            grid.Columns.Clear();
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNo", HeaderText = "#", ReadOnly = true, Width = 40, Frozen = true, SortMode = DataGridViewColumnSortMode.NotSortable });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSpace", HeaderText = "Không gian", ReadOnly = true, Width = 90, Frozen = true, SortMode = DataGridViewColumnSortMode.NotSortable });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colBlock", HeaderText = "Block", ReadOnly = true, Width = 100, SortMode = DataGridViewColumnSortMode.NotSortable });
            foreach (var t in _table.Tags)
            {
                grid.Columns.Add(new DataGridViewTextBoxColumn
                {
                    Name = "tag_" + t,
                    HeaderText = t,
                    Tag = t,
                    Width = 130,
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                });
            }
        }

        private void FillRows()
        {
            _loading = true;
            try
            {
                grid.Rows.Clear();
                string? filter = BlockFilter;
                int no = 0;
                for (int r = 0; r < _table.RowCount; r++)
                {
                    var s = _table.Sheet(r);
                    if (filter != null && !string.Equals(s.BlockName, filter, StringComparison.OrdinalIgnoreCase)) continue;
                    var values = new List<object> { (++no).ToString(CultureInfo.CurrentCulture), s.Space, s.BlockName };
                    foreach (var t in _table.Tags) values.Add(_table.Get(r, t) ?? string.Empty);
                    int i = grid.Rows.Add(values.ToArray());
                    grid.Rows[i].Tag = r;
                    for (int c = FixedCols; c < grid.Columns.Count; c++) StyleCell(grid.Rows[i].Cells[c], r, TagOf(grid.Columns[c]));
                }
                // Ẩn cột thẻ mà không khung nào đang hiện có
                for (int c = FixedCols; c < grid.Columns.Count; c++)
                {
                    string tag = TagOf(grid.Columns[c]);
                    grid.Columns[c].Visible = grid.Rows.Cast<DataGridViewRow>().Any(row => _table.Get(RowOf(row), tag) != null);
                }
            }
            finally
            {
                _loading = false;
            }
            UpdateState();
        }

        private void StyleCell(DataGridViewCell cell, int row, string tag)
        {
            bool ro = _table.IsReadOnly(row, tag);
            cell.ReadOnly = ro;
            cell.Style.BackColor = !ro && _table.IsChanged(row, tag) ? CadUi.ChangedBack : System.Drawing.Color.Empty;
            cell.Style.ForeColor = ro ? CadUi.ReadOnlyFore : System.Drawing.Color.Empty;
            if (ro && _table.Get(row, tag) == null) cell.Value = "—";
            cell.ToolTipText = ro ? (_table.Get(row, tag) == null ? "Khung tên này không có thẻ " + tag : "Thuộc tính hằng, không sửa được")
                                  : _table.IsChanged(row, tag) ? "Giá trị cũ: " + _table.Original(row, tag) : string.Empty;
        }

        /// <summary>Đồng bộ các ô hiện trên lưới từ bảng (sau đánh số, điền xuống, nhập Excel).</summary>
        private void RefreshCells()
        {
            _loading = true;
            try
            {
                foreach (DataGridViewRow row in grid.Rows)
                {
                    int r = RowOf(row);
                    for (int c = FixedCols; c < grid.Columns.Count; c++)
                    {
                        string tag = TagOf(grid.Columns[c]);
                        if (_table.Get(r, tag) is string v) row.Cells[c].Value = v;
                        StyleCell(row.Cells[c], r, tag);
                    }
                }
            }
            finally
            {
                _loading = false;
            }
            UpdateState();
        }

        private static string TagOf(DataGridViewColumn col) => col.Tag as string ?? string.Empty;

        private static int RowOf(DataGridViewRow row) => row.Tag is int i ? i : -1;

        private void UpdateState()
        {
            int changed = _table.ChangedCount;
            lblChanged.Text = changed == 0 ? "Chưa có thay đổi." : changed + " ô đã sửa, chưa ghi vào bản vẽ.";
            btnApply.Enabled = changed > 0 && ApplyChanges != null;
            btnUndo.Enabled = changed > 0;
            lblFooter.Text = grid.Rows.Count + " / " + _table.RowCount + " khung tên. Ô vàng: đã sửa. Ô xám: không có thẻ hoặc thuộc tính hằng.";
        }

        /// <summary>Chỉ số dòng bảng (theo thứ tự lưới) đang chọn; chọn &lt; 2 dòng → mọi dòng đang hiện.</summary>
        private List<int> TargetRows(bool allIfSingle)
        {
            var sel = grid.SelectedCells.Cast<DataGridViewCell>().Select(c => c.RowIndex).Distinct().OrderBy(i => i).ToList();
            if (sel.Count < 2 && allIfSingle) sel = Enumerable.Range(0, grid.Rows.Count).ToList();
            return sel.Select(i => RowOf(grid.Rows[i])).ToList();
        }

        private void grid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
        {
            if (_loading || e.RowIndex < 0 || e.ColumnIndex < FixedCols) return;
            int r = RowOf(grid.Rows[e.RowIndex]);
            string tag = TagOf(grid.Columns[e.ColumnIndex]);
            _table.Set(r, tag, grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString() ?? string.Empty);
            _loading = true;
            try { StyleCell(grid.Rows[e.RowIndex].Cells[e.ColumnIndex], r, tag); }
            finally { _loading = false; }
            UpdateState();
        }

        private void cboBlock_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (grid.Columns.Count > 0) FillRows();
        }

        private void btnNumber_Click(object? sender, EventArgs e)
        {
            if (cboTag.SelectedItem == null) return;
            var rows = TargetRows(true);
            try
            {
                int n = _table.Number(rows, cboTag.SelectedItem.ToString()!, txtFormat.Text, (int)numStart.Value);
                RefreshCells();
                lblStatus.Text = "Đã đánh số " + n + " tờ" + (rows.Count < grid.Rows.Count ? " (các dòng đang chọn)." : ".");
            }
            catch (FormatException ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnFillDown_Click(object? sender, EventArgs e)
        {
            var cell = grid.CurrentCell;
            if (cell == null || cell.ColumnIndex < FixedCols)
            {
                lblStatus.Text = "Chọn các ô cần điền trong một cột thuộc tính (ô đầu là giá trị mẫu).";
                return;
            }
            string tag = TagOf(grid.Columns[cell.ColumnIndex]);
            var rows = TargetRows(false);
            int n = _table.FillDown(rows, tag);
            RefreshCells();
            lblStatus.Text = n == 0 ? "Chọn từ 2 ô trở lên trong cột " + tag + "." : "Đã điền " + n + " ô cột " + tag + ".";
        }

        private void btnExport_Click(object? sender, EventArgs e)
        {
            var headers = _table.ExportHeaders();
            var rows = _table.ExportRows().Select(r => (IReadOnlyList<string>)r).ToList();
            string? path = CadUi.SaveTable(this, "Khung tên " + _drawingName, "Khung tên", headers, rows);
            if (path != null) lblStatus.Text = "Đã lưu: " + path + ". Sửa trong Excel (giữ cột Handle; ô số/ngày nên gõ dạng chữ), rồi bấm Nhập Excel.";
        }

        private void btnImport_Click(object? sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Nhập bảng khung tên";
                dlg.Filter = "Excel / CSV (*.xlsx;*.csv)|*.xlsx;*.csv|Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                List<List<string>> data;
                try { data = CadUi.ReadTable(dlg.FileName); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Không đọc được tệp: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int h = data.FindIndex(r => r.Any(c => string.Equals(c?.Trim(), TitleBlockTable.HandleHeader, StringComparison.OrdinalIgnoreCase)));
                if (h < 0)
                {
                    MessageBox.Show(this, "Không thấy cột \"Handle\". Hãy xuất bảng bằng nút Xuất Excel rồi sửa trên tệp đó.", Text,
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var rep = _table.Import(data[h], data.Skip(h + 1).Select(r => (IReadOnlyList<string?>)r.Cast<string?>().ToList()));
                RefreshCells();
                var msg = "Đã nhập: " + rep.Updated + " ô thay đổi, " + rep.Unchanged + " ô giữ nguyên.";
                if (rep.UnknownHandles.Count > 0) msg += " " + rep.UnknownHandles.Count + " dòng không có trong bản vẽ.";
                if (rep.UnknownTags.Count > 0) msg += " Cột bỏ qua: " + string.Join(", ", rep.UnknownTags) + ".";
                if (rep.LockedSkipped > 0) msg += " " + rep.LockedSkipped + " ô hằng bị bỏ qua.";
                lblStatus.Text = msg;
            }
        }

        private void btnUndo_Click(object? sender, EventArgs e)
        {
            _table.RejectChanges();
            RefreshCells();
            lblStatus.Text = "Đã bỏ mọi sửa đổi chưa ghi.";
        }

        private void btnApply_Click(object? sender, EventArgs e)
        {
            if (ApplyChanges == null) return;
            grid.EndEdit();
            var changes = _table.Changes();
            if (changes.Count == 0) return;
            try
            {
                Cursor = Cursors.WaitCursor;
                var res = ApplyChanges(changes);
                _table.AcceptChanges(res.SkippedChanges);
                RefreshCells();
                lblStatus.Text = "Đã ghi " + res.Updated + " thuộc tính trên " + res.Sheets + " khung tên."
                                 + (res.Skipped.Count > 0 ? " " + res.Skipped.Count + " ô KHÔNG ghi được (vẫn tô vàng, xem dòng lệnh)." : string.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Không ghi được vào bản vẽ: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void btnClose_Click(object? sender, EventArgs e) => Close();

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!e.Cancel && _table.ChangedCount > 0 && ApplyChanges != null)
            {
                var r = MessageBox.Show(this, _table.ChangedCount + " ô đã sửa chưa ghi vào bản vẽ. Đóng và bỏ các thay đổi?", Text,
                                        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (r != DialogResult.Yes) e.Cancel = true;
            }
            base.OnFormClosing(e);
        }
    }
}
