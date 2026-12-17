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
            ClientSize = new Size(440, 176);

            var card = new GlassPanel { Strong = true, Dock = DockStyle.Fill, Padding = new Padding(18, 16, 18, 14) };
            var outer = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            outer.Controls.Add(card);
            Controls.Add(outer);

            var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 26, ColumnCount = 2 };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _lblMessage.Text = "Đang chuẩn bị " + fileName + "…";
            _lblMessage.AutoEllipsis = true;
            _lblMessage.Dock = DockStyle.Fill;
            _lblMessage.TextAlign = ContentAlignment.MiddleLeft;
            _lblPercent.Text = "0%";
            _lblPercent.AutoSize = true;
            _lblPercent.Anchor = AnchorStyles.Right;
            _lblPercent.Tag = "title";
            top.Controls.Add(_lblMessage, 0, 0);
            top.Controls.Add(_lblPercent, 1, 0);

            _bar.Dock = DockStyle.Top;
            _bar.Height = 8;
            var gap = new Panel { Dock = DockStyle.Top, Height = 8 };

            _lblDetail.Text = fileName;
            _lblDetail.Tag = "muted";
            _lblDetail.Dock = DockStyle.Top;
            _lblDetail.Height = 28;
            _lblDetail.TextAlign = ContentAlignment.MiddleLeft;
            _lblDetail.AutoEllipsis = true;

            _btnCancel.Text = "Hủy";
            _btnCancel.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
            _btnCancel.Click += (s, e) => RequestCancel();
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = GlassTokens.ButtonHeight };
            _btnCancel.Location = new Point(bottom.Width - _btnCancel.Width, 0);
            bottom.Controls.Add(_btnCancel);
            bottom.Resize += (s, e) => _btnCancel.Left = bottom.ClientSize.Width - _btnCancel.Width;

            // Dock Top xếp ngược thứ tự thêm vào.
            card.Controls.Add(bottom);
            card.Controls.Add(_lblDetail);
            card.Controls.Add(_bar);
            card.Controls.Add(gap);
            card.Controls.Add(top);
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
