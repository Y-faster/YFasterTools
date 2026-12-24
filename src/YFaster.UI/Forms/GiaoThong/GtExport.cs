using System;
using System.Drawing;
using System.Windows.Forms;
using YFaster.Core.Export;
using YFaster.UI.Controls;
using YFaster.UI.Design;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Cửa sổ tiến trình nhỏ cho việc dài chạy trên luồng AutoCAD (đọc bản vẽ, rải cọc). Gọi <see cref="Step"/> giữa các bước:
    /// cửa sổ tự vẽ lại ngay, không cần vòng lặp thông điệp. Dispose để đóng.
    /// Ghi tệp Excel thì dùng <see cref="ExcelExport"/> (chạy nền, có Hủy).
    /// </summary>
    public sealed class GtProgressDialog : YTFormBase
    {
        private readonly Label _lbl = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 8) };
        private readonly GlassProgressBar _bar = new GlassProgressBar { Dock = DockStyle.Fill, Height = 8, Margin = Padding.Empty };

        private GtProgressDialog(string title)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ControlBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(12);
            KeyPreview = false;

            var card = new GlassPanel { Strong = true, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(16, 14, 16, 16) };
            var table = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, MinimumSize = new Size(380, 0) };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _lbl.MaximumSize = new Size(480, 0);
            table.Controls.Add(_lbl, 0, 0);
            table.Controls.Add(_bar, 0, 1);
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 8));
            card.Controls.Add(table);
            Controls.Add(card);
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

        /// <summary>Cập nhật dòng chữ và phần trăm (0..100; âm = chưa rõ phần trăm).</summary>
        public void Step(string text, int percent)
        {
            if (IsDisposed) return;
            _lbl.Text = text ?? string.Empty;
            _bar.Indeterminate = percent < 0;
            if (percent >= 0) _bar.Value = Math.Max(0, Math.Min(100, percent));
            Refresh();
        }

        /// <summary>Bước <paramref name="done"/>/<paramref name="total"/> của phần việc chiếm khoảng [<paramref name="from"/>, <paramref name="to"/>] %.</summary>
        public void Step(string text, int done, int total, int from, int to)
            => Step(text, total <= 0 ? from : from + (int)Math.Round((to - from) * (double)done / total));

        // Esc không đóng cửa sổ tiến trình
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) => keyData == Keys.Escape || base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>Tên cũ của nhóm Giao thông, giữ để không phải sửa nơi gọi; chuyển hết sang <see cref="ExcelExport"/>.</summary>
    public static class GtExcelExport
    {
        /// <summary>Xem <see cref="ExcelExport.SaveWithProgress"/>. Trả true khi đã bắt đầu ghi (ghi xong sẽ báo và hỏi mở tệp).</summary>
        public static bool SaveWithProgress(IWin32Window? owner, string path, Func<XlsxWorkbook> build, string? summary = null, string title = "Xuất Excel")
            => ExcelExport.SaveWithProgress(owner, path, build, summary, title);

        /// <summary>Thông báo đã xuất xong và hỏi có mở tệp ngay không (cùng hộp thoại với ExportRunner).</summary>
        public static void AskOpen(IWin32Window? owner, string path, string? summary = null, string title = "Xuất Excel")
            => new ExportDoneForm(title, path, summary ?? string.Empty, TimeSpan.Zero).Show(owner);
    }
}
