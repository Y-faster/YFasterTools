using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;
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
                dlg.Title = "Xuất CSV";
                dlg.Filter = "Tệp CSV (*.csv)|*.csv|Tất cả tệp (*.*)|*.*";
                dlg.DefaultExt = "csv";
                dlg.AddExtension = true;
                dlg.OverwritePrompt = true;
                dlg.FileName = SafeFileName(Text) + ".csv";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    resultGrid.ExportCsv(dlg.FileName);
                    lblStatus.Text = "Đã lưu: " + dlg.FileName;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                                        || ex is System.Security.SecurityException)
                {
                    MessageBox.Show(this, "Không lưu được tệp: " + ex.Message, Text,
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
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
