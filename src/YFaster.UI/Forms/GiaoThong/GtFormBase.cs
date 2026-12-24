using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Form gốc của hộp thoại Giao thông: không modal (mở bằng Application.ShowModelessDialog, vẫn thao tác được bản vẽ),
    /// bố cục tự co giãn theo cỡ chữ (TableLayoutPanel AutoSize: không đặt tọa độ cứng, chữ to hơn 96 dpi hay Windows phóng chữ
    /// cũng không chồng lên ô nhập), các hàm dựng control dùng chung.
    /// </summary>
    public class GtFormBase : YTFormBase
    {
        protected readonly Label StatusLabel = new Label { AutoSize = false, Text = string.Empty };

        public GtFormBase()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true; // không modal: thu nhỏ được để nhìn bản vẽ
            StartPosition = FormStartPosition.CenterScreen;
        }

        /// <summary>Đang chờ AutoCAD (chọn trên màn hình, rải cọc, xuất bảng): khóa các nút để không gửi hai lệnh chồng nhau.</summary>
        protected bool Busy { get; private set; }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Đang chờ AutoCAD (chọn trên màn hình, rải cọc): không đóng, tránh callback chạy trên form đã hủy
            if (Busy && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                SetStatus("Đang chờ AutoCAD: nhấn Esc trên bản vẽ để hủy chọn, hoặc đợi lệnh chạy xong rồi đóng.", true);
            }
            base.OnFormClosing(e);
        }

        protected void SetBusy(bool busy, string? status = null)
        {
            if (IsDisposed) return;
            Busy = busy;
            UseWaitCursor = busy;
            SetEnabled(this, !busy);
            if (status != null) SetStatus(status, false);
        }

        private static void SetEnabled(Control parent, bool on)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is Button || c is GroupBox || c is DataGridView) c.Enabled = on;
                else if (c is Panel) SetEnabled(c, on); // TableLayoutPanel/FlowLayoutPanel chứa nút
            }
        }

        protected void SetStatus(string text, bool error)
        {
            StatusLabel.ForeColor = error ? ThemeHelper.Danger : ThemeHelper.Fore;
            StatusLabel.Text = text ?? string.Empty;
        }

        protected static ComboBox Combo(int width = 300) => new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width };

        protected static CheckBox Check(string text) => new CheckBox { Text = text, AutoSize = true };

        protected static NumericUpDown Num(decimal min, decimal max, int decimals)
            => new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = decimals, Width = 84, Increment = decimals > 1 ? 0.5m : 1 };

        protected static decimal Clamp(NumericUpDown n, double v)
            => double.IsNaN(v) || v <= (double)n.Minimum ? n.Minimum : v >= (double)n.Maximum ? n.Maximum : (decimal)v;

        /// <summary>Nhóm tự cao/rộng theo nội dung; các dòng xếp dọc. Neo trái-phải để mọi nhóm rộng bằng nhau trong <see cref="Stack"/>.</summary>
        protected static GroupBox Group(string text, params Control[] rows)
        {
            var body = Stack(rows);
            body.AutoSize = false; // nhóm tự đặt kích thước thân
            var g = new AutoGroupBox(body)
            {
                Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 6, 8, 8),
                Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 0, 8),
            };
            return g;
        }

        /// <summary>
        /// GroupBox co theo thân (một TableLayoutPanel): thân đặt đúng vùng trong khung (tính cả chiều cao chữ tiêu đề nhóm theo font thật),
        /// rộng bằng nhóm. Không dùng Dock.Fill vì GroupBox AutoSize + con Dock.Fill tự phình (vòng lặp kích thước).
        /// </summary>
        private sealed class AutoGroupBox : GroupBox
        {
            private readonly Control _body;

            public AutoGroupBox(Control body)
            {
                _body = body;
                Controls.Add(body);
            }

            public override Size GetPreferredSize(Size proposedSize)
            {
                var d = DisplayRectangle;
                var b = _body.GetPreferredSize(Size.Empty);
                return new Size(b.Width + (Width - d.Width), b.Height + (Height - d.Height));
            }

            protected override void OnLayout(LayoutEventArgs levent)
            {
                var d = DisplayRectangle;
                _body.SetBounds(d.X, d.Y, Math.Max(d.Width, 1), _body.GetPreferredSize(Size.Empty).Height);
            }
        }

        /// <summary>Các control xếp dọc, mỗi control một dòng cao theo nội dung.</summary>
        protected static TableLayoutPanel Stack(params Control[] rows)
        {
            var t = NewTable(1, rows.Length);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); // co theo dòng rộng nhất, giãn khi nhóm rộng hơn
            for (int i = 0; i < rows.Length; i++)
            {
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                t.Controls.Add(rows[i], 0, i);
            }
            return t;
        }

        /// <summary>Một dòng: các control đặt nối nhau, mỗi cột rộng theo chữ, căn giữa theo chiều cao dòng.</summary>
        protected static TableLayoutPanel Inline(params Control[] items) => Table(items.Length, items);

        /// <summary>Bảng <paramref name="columns"/> cột (ô null = để trống); cột rộng theo ô rộng nhất nên chữ và ô nhập thẳng hàng.</summary>
        protected static TableLayoutPanel Table(int columns, params Control?[] cells)
        {
            int rowCount = (cells.Length + columns - 1) / columns;
            var t = NewTable(columns, rowCount);
            for (int c = 0; c < columns; c++) t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int r = 0; r < rowCount; r++) t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            for (int i = 0; i < cells.Length; i++)
            {
                var c = cells[i];
                if (c == null) continue;
                if (c.Anchor == (AnchorStyles.Top | AnchorStyles.Left)) c.Anchor = AnchorStyles.Left; // mặc định: căn giữa dọc
                t.Controls.Add(c, i % columns, i / columns);
            }
            return t;
        }

        private static TableLayoutPanel NewTable(int columns, int rows) => new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = columns, RowCount = rows,
            Margin = Padding.Empty, Padding = Padding.Empty, Anchor = AnchorStyles.Left | AnchorStyles.Right,
        };

        /// <summary>
        /// Dựng thân form: tiêu đề, dòng mô tả (tự xuống dòng), các nhóm, thanh trạng thái + nút ở đáy.
        /// Form tự co theo nội dung (rộng tối thiểu <paramref name="minWidth"/> ở 96 dpi).
        /// </summary>
        protected void BuildLayout(string title, string description, int minWidth, IEnumerable<Control> groups, params Button[] buttons)
        {
            var titleLabel = new Label { Text = title, AutoSize = true, Font = Design.GlassRenderer.CreateTitleFont(Font.SizeInPoints * Design.GlassTokens.TitleSize / Design.GlassTokens.FontSize), Tag = "title", Margin = new Padding(0, 0, 0, 4) };
            var desc = new Label { Text = description, AutoSize = true, MaximumSize = new Size(minWidth, 0), Tag = "muted", Margin = new Padding(0, 0, 0, 8) };

            StatusLabel.AutoSize = true;
            StatusLabel.MaximumSize = new Size(Math.Max(200, minWidth - 260), 0);
            StatusLabel.Anchor = AnchorStyles.Left;
            var bar = new YFaster.UI.Controls.FooterBar
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 + buttons.Length, RowCount = 1,
                Margin = Padding.Empty, Padding = new Padding(12, 8, 12, 8), Dock = DockStyle.Bottom,
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bar.Controls.Add(StatusLabel, 0, 0);
            for (int i = 0; i < buttons.Length; i++)
            {
                bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                buttons[i].Anchor = AnchorStyles.Right;
                bar.Controls.Add(buttons[i], i + 1, 0);
            }

            var all = new List<Control> { titleLabel, desc };
            all.AddRange(groups);
            var root = Stack(all.ToArray());
            root.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            root.MinimumSize = new Size(minWidth, 0);
            root.Location = new Point(12, 12);
            root.Margin = new Padding(0, 0, 12, 4);

            // Nội dung cuộn trong khung; thanh trạng thái + nút ghim ở đáy (luôn thấy nút Rải cọc dù màn hình thấp hoặc chữ to)
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty, Padding = Padding.Empty };
            scroll.Controls.Add(root);
            Controls.Add(scroll); // thêm trước: Dock.Fill lấy phần còn lại sau thanh đáy
            Controls.Add(bar);
            _layoutRoot = root;
            _layoutBar = bar;
            AutoSize = false;
            ClientSize = new Size(minWidth + 24, 600);
        }

        private Control? _layoutRoot, _layoutBar;

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e); // co giãn DPI + khôi phục vị trí
            FitToScreen();
        }

        /// <summary>
        /// Cao vừa nội dung nhưng không vượt vùng làm việc của màn hình (trừ taskbar); thiếu chỗ thì nội dung cuộn, nút đáy vẫn hiện.
        /// </summary>
        private void FitToScreen()
        {
            if (_layoutRoot == null || _layoutBar == null) return;
            _layoutRoot.PerformLayout();
            var wa = Screen.FromRectangle(Bounds).WorkingArea;
            int frameW = Width - ClientSize.Width, frameH = Height - ClientSize.Height;
            int w = _layoutRoot.Right + _layoutRoot.Margin.Right;
            int h = _layoutRoot.Bottom + _layoutRoot.Margin.Bottom + _layoutBar.Height;
            int maxH = wa.Height - frameH - 8;
            if (h > maxH)
            {
                h = maxH;
                w += SystemInformation.VerticalScrollBarWidth;
            }
            ClientSize = new Size(Math.Min(w, wa.Width - frameW), h);
            int x = Math.Max(wa.Left, Math.Min(Left, wa.Right - Width));
            int y = Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height));
            Location = new Point(x, y);
        }

        protected static Label Lbl(string text, string? tag = null) => new Label { Text = text, AutoSize = true, Tag = tag };

        protected static T Place<T>(Control parent, T c, int x, int y) where T : Control
        {
            c.Location = new Point(x, y);
            parent.Controls.Add(c);
            return c;
        }

        /// <summary>Nút rộng tối thiểu <paramref name="width"/>, tự nới theo chữ (không cắt chữ khi font to).</summary>
        protected static Button Btn(string text, int width, string? tag = null) => new Button
        {
            Text = text, Size = new Size(width, 28), MinimumSize = new Size(width, 28), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowOnly,
            Padding = new Padding(4, 0, 4, 0), Tag = tag,
        };

        protected static void SelectItem(ComboBox c, string? value)
        {
            int idx = -1;
            if (!string.IsNullOrWhiteSpace(value))
                for (int i = 0; i < c.Items.Count; i++)
                    if (string.Equals(c.Items[i] as string, value, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
            c.SelectedIndex = idx >= 0 ? idx : (c.Items.Count > 0 ? 0 : -1);
        }

        protected static void Fill(ComboBox c, string first, System.Collections.Generic.IEnumerable<string> items)
        {
            string? keep = c.SelectedItem as string;
            c.Items.Clear();
            c.Items.Add(first);
            foreach (var it in items) c.Items.Add(it);
            SelectItem(c, keep);
        }
    }
}
