using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using YFaster.UI.Controls;
using YFaster.UI.Design;

namespace YFaster.UI.Forms
{
    /// <summary>Hộp tiến trình xuất tệp (không modal), có nút Hủy. Do <see cref="ExportRunner"/> mở và đóng.</summary>
    public sealed class ExportProgressForm : YTFormBase
    {
        private readonly CancellationTokenSource? _cts;
        private readonly Label _lblMessage = new Label();
        private readonly Label _lblPercent = new Label();
        private readonly Label _lblDetail = new Label();
        private readonly GlassProgressBar _bar = new GlassProgressBar();
        private readonly GlassButton _btnCancel = new GlassButton();
        private bool _finished;

        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public ExportProgressForm() : this("Xuất tệp", "tep.xlsx", null) { }

        public ExportProgressForm(string title, string fileName, CancellationTokenSource? cts)
        {
            _cts = cts;
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            // Không đặt tọa độ cứng: form và bảng tự giãn theo cỡ chữ thật của máy.
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(12);

            var card = new GlassPanel { Strong = true, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(18, 14, 18, 14) };
            var t = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, MinimumSize = new Size(400, 0) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _lblMessage.Text = "Đang chuẩn bị " + fileName + "…";
            _lblMessage.AutoSize = true;
            _lblMessage.MaximumSize = new Size(480, 0);
            _lblMessage.Anchor = AnchorStyles.Left;
            _lblPercent.Text = "0%";
            _lblPercent.AutoSize = true;
            _lblPercent.Anchor = AnchorStyles.Right;
            _lblPercent.Tag = "title";
            _bar.Dock = DockStyle.Fill;
            _bar.Margin = new Padding(0, 8, 0, 6);
            _lblDetail.Text = fileName;
            _lblDetail.Tag = "muted";
            _lblDetail.AutoSize = true;
            _lblDetail.MaximumSize = new Size(480, 0);
            _lblDetail.Anchor = AnchorStyles.Left;
            _btnCancel.Text = "Hủy";
            _btnCancel.Anchor = AnchorStyles.Right;
            _btnCancel.Margin = new Padding(0, 10, 0, 0);
            _btnCancel.Click += (s, e) => RequestCancel();

            t.Controls.Add(_lblMessage, 0, 0);
            t.Controls.Add(_lblPercent, 1, 0);
            t.Controls.Add(_bar, 0, 1); t.SetColumnSpan(_bar, 2);
            t.Controls.Add(_lblDetail, 0, 2); t.SetColumnSpan(_lblDetail, 2);
            t.Controls.Add(_btnCancel, 0, 3); t.SetColumnSpan(_btnCancel, 2);
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.Controls.Add(t);
            Controls.Add(card);
            CancelButton = _btnCancel;
        }

        /// <summary>Cập nhật tiến độ (luồng giao diện).</summary>
        public void Report(ExportProgress p)
        {
            if (IsDisposed || _finished) return;
            _bar.Value = p.Percent;
            _lblPercent.Text = p.Percent + "%";
            if (!string.IsNullOrEmpty(p.Message)) _lblMessage.Text = p.Message;
            if (p.Detail != null) _lblDetail.Text = p.Detail;
        }

        /// <summary>Đóng hộp khi tác vụ đã kết thúc (thành công, lỗi hoặc hủy).</summary>
        internal void Finish()
        {
            _finished = true;
            if (!IsDisposed) Close();
        }

        private void RequestCancel()
        {
            if (_finished || _cts == null) { Close(); return; }
            try { _cts.Cancel(); } catch (ObjectDisposedException) { }
            _btnCancel.Enabled = false;
            _lblMessage.Text = "Đang hủy…";
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Đóng bằng X/Esc khi còn đang chạy = Hủy; hộp tự đóng khi tác vụ dừng hẳn.
            if (!_finished && e.CloseReason == CloseReason.UserClosing && _cts != null)
            {
                e.Cancel = true;
                RequestCancel();
                return;
            }
            base.OnFormClosing(e);
        }
    }
}
