using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using YFaster.Core.Export;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Cửa sổ tiến trình nhỏ cho việc dài chạy trên luồng AutoCAD (đọc bản vẽ, ghi Excel). Gọi <see cref="Step"/> giữa các bước:
    /// cửa sổ tự vẽ lại ngay, không cần vòng lặp thông điệp. Dispose để đóng.
    /// </summary>
    public sealed class GtProgressDialog : YTFormBase
    {
        private readonly Label _lbl = new Label { AutoSize = false, Location = new Point(12, 12), Size = new Size(396, 36) };
        private readonly ProgressBar _bar = new ProgressBar { Location = new Point(12, 52), Size = new Size(396, 20), Minimum = 0, Maximum = 100 };

        private GtProgressDialog(string title)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ControlBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(420, 86);
            Controls.Add(_lbl);
            Controls.Add(_bar);
            KeyPreview = false;
        }

        /// <summary>Hiện cửa sổ tiến trình (không modal) trên <paramref name="owner"/>.</summary>
        public static GtProgressDialog Start(string title, IWin32Window? owner = null)
        {
            var d = new GtProgressDialog(title);
            if (owner is Form f && !f.IsDisposed) d.Show(f);
            else d.Show();
            d.Refresh();
            return d;
        }

        /// <summary>Cập nhật dòng chữ và phần trăm (0..100; âm = chạy liên tục không rõ phần trăm).</summary>
        public void Step(string text, int percent)
        {
            if (IsDisposed) return;
            _lbl.Text = text ?? string.Empty;
            if (percent < 0)
            {
                _bar.Style = ProgressBarStyle.Marquee;
            }
            else
            {
                _bar.Style = ProgressBarStyle.Continuous;
                _bar.Value = Math.Max(0, Math.Min(100, percent));
            }
            Refresh();
        }

        /// <summary>Bước <paramref name="done"/>/<paramref name="total"/> của phần việc chiếm khoảng [<paramref name="from"/>, <paramref name="to"/>] %.</summary>
        public void Step(string text, int done, int total, int from, int to)
            => Step(text, total <= 0 ? from : from + (int)Math.Round((to - from) * (double)done / total));

        // Esc không đóng cửa sổ tiến trình
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) => keyData == Keys.Escape || base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>
    /// Xuất Excel của nhóm Giao thông (quy tắc Yan 17/12/2026): thanh tiến trình, thông báo hoàn thành, hỏi mở tệp.
    /// Tạm riêng cho GT; khi ExportRunner chung (giao diện chung) vào main thì chuyển sang dùng nó.
    /// </summary>
    public static class GtExcelExport
    {
        /// <summary>
        /// Tạo workbook (<paramref name="build"/>) và ghi ra <paramref name="path"/> với thanh tiến trình; xong thì báo và hỏi mở tệp.
        /// Lỗi ghi tệp (tệp đang mở trong Excel...) báo bằng hộp thoại, trả false.
        /// </summary>
        public static bool SaveWithProgress(IWin32Window? owner, string path, Func<XlsxWorkbook> build, string? summary = null, string title = "Xuất Excel")
        {
            if (build == null) throw new ArgumentNullException(nameof(build));
            try
            {
                using (var p = GtProgressDialog.Start(title, owner))
                {
                    p.Step("Đang tạo bảng...", 30);
                    var wb = build();
                    p.Step("Đang ghi tệp " + Path.GetFileName(path) + "...", 70);
                    wb.Save(path);
                    p.Step("Xong.", 100);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException
                                       || ex is ArgumentException || ex is NotSupportedException)
            {
                MessageBox.Show(owner, "Không ghi được tệp (đường dẫn sai hoặc tệp đang mở trong Excel?):\n" + ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            AskOpen(owner, path, summary, title);
            return true;
        }

        /// <summary>Thông báo đã xuất xong và hỏi có mở tệp ngay không.</summary>
        public static void AskOpen(IWin32Window? owner, string path, string? summary = null, string title = "Xuất Excel")
        {
            string msg = "Đã xuất xong" + (string.IsNullOrWhiteSpace(summary) ? "." : ": " + summary) + "\n" + path + "\n\nMở tệp ngay?";
            if (MessageBox.Show(owner, msg, title, MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || ex is FileNotFoundException)
            {
                MessageBox.Show(owner, "Không mở được tệp: " + ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
