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

        /// <summary>Bảng kết quả bên trong (để đăng ký <see cref="ResultGrid.RowActivated"/>...).</summary>
        public ResultGrid Grid => resultGrid;

        /// <summary>
        /// Tạo workbook riêng khi xuất .xlsx (bảng có định dạng số, nhiều sheet, tiêu đề theo mẫu).
        /// Null = ghi bảng đang hiển thị thành một sheet, ô dạng số được chuyển thành số.
        /// </summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Func<XlsxWorkbook>? ExcelWorkbookFactory { get; set; }

        private void btnCopy_Click(object? sender, EventArgs e)
        {
            try
            {
                resultGrid.CopyToClipboard();
                lblStatus.Text = "Đã sao chép " + resultGrid.RowCount + " dòng. Dán (Ctrl+V) vào Excel.";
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
                        resultGrid.ExportCsv(dlg.FileName);
                        lblStatus.Text = "Đã lưu: " + dlg.FileName;
                        return;
                    }

                    // Dựng workbook ở luồng giao diện (nhà máy có thể đọc dữ liệu đã lấy từ bản vẽ),
                    // chỉ phần ghi tệp chạy nền, có tiến trình và hỏi mở tệp khi xong.
                    var wb = ExcelWorkbookFactory?.Invoke() ?? DefaultWorkbook();
                    int rowCount = 0;
                    foreach (var sh in wb.Sheets) rowCount += sh.Rows.Count;
                    string summary = wb.Sheets.Count + " sheet, " + rowCount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " dòng";
                    ExportRunner.Run(this, "Xuất bảng ra Excel", dlg.FileName, (temp, progress, ct) =>
                    {
                        progress.Report(new ExportProgress(30, "Đang ghi " + Path.GetFileName(dlg.FileName), summary));
                        ct.ThrowIfCancellationRequested();
                        wb.Save(temp);
                        return summary;
                    }, path => { if (!IsDisposed) lblStatus.Text = "Đã lưu: " + path; });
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
