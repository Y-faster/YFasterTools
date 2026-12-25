using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using YFaster.Core.Export;
using YFaster.UI.Controls;

namespace YFaster.UI.Forms
{
    /// <summary>Form bảng kết quả dùng chung cho mọi lệnh thống kê (chiều dài, khối lượng, danh sách tuyến...).</summary>
    public partial class TableResultForm : YTFormBase
    {
        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public TableResultForm()
        {
            InitializeComponent();
        }

        /// <param name="title">Tiêu đề (cũng là tiêu đề cửa sổ và tên tệp CSV gợi ý).</param>
        /// <param name="subtitle">Phụ đề, ví dụ tên bản vẽ/bộ lọc. Rỗng thì ẩn.</param>
        /// <param name="headers">Tiêu đề cột.</param>
        /// <param name="rows">Các dòng dữ liệu (chuỗi đã định dạng sẵn).</param>
        /// <param name="footer">Chân trang, ví dụ tổng cộng. Rỗng thì ẩn.</param>
        public TableResultForm(string title, string subtitle, IReadOnlyList<string> headers,
                               IReadOnlyList<IReadOnlyList<string>> rows, string footer)
            : this()
        {
            Text = string.IsNullOrWhiteSpace(title) ? "Kết quả" : title;
            lblTitle.Text = title ?? string.Empty;
            lblTitle.Visible = !string.IsNullOrWhiteSpace(title);
            lblSubtitle.Text = subtitle ?? string.Empty;
            lblSubtitle.Visible = !string.IsNullOrWhiteSpace(subtitle);
            lblFooter.Text = footer ?? string.Empty;
            lblFooter.Visible = !string.IsNullOrWhiteSpace(footer);
            lblStatus.Text = string.Empty;
            resultGrid.SetData(headers, rows);
        }

        /// <summary>Bảng kết quả bên trong (để đăng ký <see cref="ResultGrid.RowActivated"/>...). Có nhiều thẻ thì đây là bảng của thẻ đầu.</summary>
        public ResultGrid Grid => resultGrid;

        private TabControl? _tabs;

        /// <summary>Bảng của thẻ đang chọn (không có thẻ = <see cref="Grid"/>): nút Sao chép và xuất CSV dùng bảng này.</summary>
        public ResultGrid ActiveGrid => _tabs?.SelectedTab?.Controls.Count > 0 && _tabs.SelectedTab.Controls[0] is ResultGrid g ? g : resultGrid;

        /// <summary>
        /// Thêm một thẻ bảng (ví dụ "Giếng", "Tổng hợp"). Lần gọi đầu chuyển bảng chính vào thẻ <paramref name="firstTabTitle"/>.
        /// Xuất Excel không đổi (dùng <see cref="ExcelWorkbookFactory"/> nếu có).
        /// </summary>
        public ResultGrid AddTab(string firstTabTitle, string title, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows)
        {
            if (_tabs == null)
            {
                var parent = resultGrid.Parent as TableLayoutPanel;
                _tabs = new YFaster.UI.Controls.GlassTabControl { Dock = DockStyle.Fill, Margin = resultGrid.Margin };
                var first = new TabPage(string.IsNullOrWhiteSpace(firstTabTitle) ? "Bảng 1" : firstTabTitle);
                if (parent != null)
                {
                    var pos = parent.GetCellPosition(resultGrid);
                    parent.Controls.Remove(resultGrid);
                    parent.Controls.Add(_tabs, pos.Column, pos.Row);
                }
                else
                {
                    Controls.Add(_tabs);
                }
                resultGrid.Dock = DockStyle.Fill;
                first.Controls.Add(resultGrid);
                _tabs.TabPages.Add(first);
            }
            var grid = new ResultGrid { Dock = DockStyle.Fill };
            grid.SetData(headers, rows);
            var page = new TabPage(string.IsNullOrWhiteSpace(title) ? "Bảng " + (_tabs.TabPages.Count + 1) : title);
            page.Controls.Add(grid);
            _tabs.TabPages.Add(page);
            return grid;
        }

        /// <summary>
        /// Tạo workbook riêng khi xuất .xlsx (bảng có định dạng số, nhiều sheet, tiêu đề theo mẫu).
        /// Null = ghi bảng đang hiển thị thành một sheet, ô dạng số được chuyển thành số.
        /// </summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Func<XlsxWorkbook>? ExcelWorkbookFactory { get; set; }

        /// <summary>
        /// Giữ để tương thích: từ khi có giao diện chung, xuất .xlsx LUÔN có thanh tiến trình, báo xong và hỏi mở tệp
        /// (<see cref="ExcelExport.SaveWithProgress"/>), giá trị này không còn tác dụng.
        /// </summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool ExportWithProgress { get; set; }

        /// <summary>
        /// Bật nút "Chèn bảng vào CAD". Null = dùng bảng đang hiển thị (<see cref="CurrentTable"/>).
        /// Nút đóng form và đặt <see cref="CadTableToInsert"/>; lệnh gọi form tự hỏi điểm chèn sau khi form đóng.
        /// </summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Func<TableData>? CadTableFactory { get; set; }

        /// <summary>Hiện nút "Chèn bảng vào CAD" (mặc định bật khi chạy trong AutoCAD).</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool AllowCadInsert
        {
            get => btnCad.Visible;
            set => btnCad.Visible = value;
        }

        /// <summary>
        /// Form không modal: bấm "Chèn bảng vào CAD" gọi sự kiện này (form vẫn mở) thay cho đóng form.
        /// Không có ai đăng ký thì giữ cách cũ: đóng form, đặt <see cref="CadTableToInsert"/>.
        /// </summary>
        public event Action<TableData>? CadInsertRequested;

        /// <summary>Bảng người dùng yêu cầu chèn vào bản vẽ (null = không yêu cầu).</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public TableData? CadTableToInsert { get; private set; }

        /// <summary>Bảng đang hiển thị (tiêu đề, cột, dòng; dòng chân trang nếu có) dạng <see cref="TableData"/>.</summary>
        public TableData CurrentTable()
        {
            var t = new TableData(lblTitle.Visible ? lblTitle.Text : Text, resultGrid.Headers);
            foreach (var r in resultGrid.Rows)
            {
                var cells = new string[t.ColumnCount];
                for (int i = 0; i < cells.Length; i++) cells[i] = r != null && i < r.Count ? r[i] ?? string.Empty : string.Empty;
                t.AddRow(cells);
                for (int i = 0; i < cells.Length; i++)
                    if (ToCellValue(cells[i]) is double) t.NumericColumns.Add(i);
            }
            if (lblFooter.Visible && t.ColumnCount > 0)
            {
                var cells = new string[t.ColumnCount];
                for (int i = 0; i < cells.Length; i++) cells[i] = string.Empty;
                cells[0] = lblFooter.Text;
                t.AddRow(cells);
                t.TotalRowIndex = t.Rows.Count - 1;
                if (t.ColumnCount > 1) t.Merges.Add(new TableMerge(t.TotalRowIndex, 0, 1, t.ColumnCount));
            }
            return t;
        }

        private void btnCad_Click(object? sender, EventArgs e)
        {
            try
            {
                var table = CadTableFactory?.Invoke() ?? CurrentTable();
                var handler = CadInsertRequested;
                if (handler != null)
                {
                    handler(table);
                    return;
                }
                CadTableToInsert = table;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Không tạo được bảng: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnCopy_Click(object? sender, EventArgs e)
        {
            try
            {
                var g = ActiveGrid;
                g.CopyToClipboard();
                lblStatus.Text = "Đã sao chép " + g.RowCount + " dòng. Dán (Ctrl+V) vào Excel.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Không sao chép được: " + ex.Message, Text,
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnExport_Click(object? sender, EventArgs e)
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "Xuất bảng";
                dlg.Filter = "Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv";
                dlg.DefaultExt = "xlsx";
                dlg.AddExtension = true;
                dlg.OverwritePrompt = true;
                dlg.FileName = SafeFileName(Text) + ".xlsx";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    if (string.Equals(Path.GetExtension(dlg.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
                    {
                        ActiveGrid.ExportCsv(dlg.FileName);
                        lblStatus.Text = "Đã lưu: " + dlg.FileName;
                        return;
                    }

                    // Mọi lần xuất .xlsx đều có tiến trình, báo xong và hỏi mở tệp (quy tắc Yan 17/12/2026).
                    // Workbook dựng ở luồng giao diện, chỉ phần ghi tệp chạy nền.
                    ExcelExport.SaveWithProgress(this, dlg.FileName, () => ExcelWorkbookFactory?.Invoke() ?? DefaultWorkbook(),
                        null, "Xuất Excel", path => { if (!IsDisposed) lblStatus.Text = "Đã lưu: " + path; });
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                                        || ex is System.Security.SecurityException)
                {
                    MessageBox.Show(this, "Không lưu được tệp (tệp đang mở trong Excel?): " + ex.Message, Text,
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        /// <summary>Một sheet từ bảng đang hiển thị: tiêu đề, phụ đề, chân trang; ô số (theo vùng hiện hành) ghi thành số.</summary>
        private XlsxWorkbook DefaultWorkbook()
        {
            var wb = new XlsxWorkbook();
            var sh = wb.AddSheet(SafeFileName(Text));
            if (lblTitle.Visible) sh.TitleLines.Add(lblTitle.Text);
            if (lblSubtitle.Visible) sh.TitleLines.Add(lblSubtitle.Text);
            sh.Headers.AddRange(resultGrid.Headers);
            foreach (var r in resultGrid.Rows)
            {
                var vals = new object?[r?.Count ?? 0];
                for (int i = 0; i < vals.Length; i++) vals[i] = ToCellValue(r![i]);
                sh.AddRow(vals);
            }
            if (lblFooter.Visible) sh.AddRow(lblFooter.Text).Bold = true;
            return wb;
        }

        private static object? ToCellValue(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return s;
            string t = s!.Trim();
            // Giữ chuỗi có số 0 đứng đầu (tên điểm "001") và chuỗi có chữ
            if (t.Length > 1 && t[0] == '0' && char.IsDigit(t[1])) return s;
            return double.TryParse(t, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out double d)
                ? (object)d : s;
        }

        private void btnClose_Click(object? sender, EventArgs e)
        {
            Close();
        }

        /// <summary>Bỏ ký tự không hợp lệ trong tên tệp (\ / : * ? " &lt; &gt; | ...), giữ tiếng Việt có dấu.</summary>
        private static string SafeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name?.Length ?? 0);
            foreach (char ch in name ?? string.Empty)
            {
                sb.Append(Array.IndexOf(invalid, ch) >= 0 || char.IsControl(ch) ? '_' : ch);
            }
            string s = sb.ToString().Trim().TrimEnd('.', ' ');
            if (s.Length > 100) s = s.Substring(0, 100).TrimEnd('.', ' ');
            return s.Length == 0 ? "KetQua" : s;
        }
    }
}
