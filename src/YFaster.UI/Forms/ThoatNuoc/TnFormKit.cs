using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace YFaster.UI.Forms.ThoatNuoc
{
    /// <summary>Dựng nhanh các control dùng chung cho form Thoát nước (bố cục bằng TableLayoutPanel, co giãn theo DPI).</summary>
    internal static class TnFormKit
    {
        public const string GroundFromRim = "(Cao độ nắp giếng hai đầu)";

        public static TableLayoutPanel Grid(int columns)
        {
            var t = new TableLayoutPanel
            {
                ColumnCount = columns,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Padding = new Padding(0),
                Margin = new Padding(0),
            };
            for (int i = 0; i < columns; i++)
                t.ColumnStyles.Add(new ColumnStyle(i == columns - 1 ? SizeType.Percent : SizeType.AutoSize, 100));
            return t;
        }

        /// <summary>
        /// GroupBox cao theo nội dung, TÍNH LẠI mỗi lần bố cục (font thật trên máy người dùng có thể to hơn ~1,25 lần so với lúc dựng form,
        /// nên không chốt chiều cao lúc khởi tạo). <paramref name="minContentHeight"/>: chiều cao tối thiểu cho nội dung cuộn được
        /// (danh sách, lưới); <paramref name="measure"/>: control dùng để đo (mặc định chính nội dung).
        /// </summary>
        public static GroupBox Group(string text, Control content, int? minContentHeight = null, Control? measure = null)
        {
            var g = new TnGroupBox(content, measure ?? content, minContentHeight ?? 0)
            {
                Text = text,
                Dock = DockStyle.Top,
                Padding = new Padding(8, 4, 8, 6),
            };
            return g;
        }

        /// <summary>GroupBox Dock = Top, nội dung Dock = Fill, chiều cao = nội dung đo theo chiều rộng hiện tại + khung (kể cả chữ tiêu đề theo font thật).</summary>
        private sealed class TnGroupBox : GroupBox
        {
            private readonly Control _measure;
            private readonly int _min;
            private bool _sizing;

            public TnGroupBox(Control content, Control measure, int minContentHeight)
            {
                _measure = measure;
                _min = minContentHeight;
                content.Dock = DockStyle.Fill;
                Controls.Add(content);
                Height = minContentHeight + 40;
            }

            protected override void OnLayout(LayoutEventArgs levent)
            {
                base.OnLayout(levent);
                if (_sizing) return;
                var d = DisplayRectangle;
                int w = Math.Max(_measure == Controls[0] ? d.Width : _measure.Width, 50);
                // Panel thường (không AutoSize) không đo được nội dung: chỉ dùng chiều cao tối thiểu
                int measured = _measure is TableLayoutPanel || _measure.AutoSize ? _measure.GetPreferredSize(new Size(w, 0)).Height : 0;
                int body = Math.Max(Scale(_min), measured);
                int want = body + (Height - d.Height);
                if (want == Height) return;
                _sizing = true;
                try { Height = want; }
                finally { _sizing = false; }
            }

            protected override void OnFontChanged(EventArgs e)
            {
                base.OnFontChanged(e);
                PerformLayout();
            }

            /// <summary>Chiều cao tối thiểu (thiết kế ở Segoe UI 9pt, 96 dpi) phóng theo chiều cao chữ thực tế.</summary>
            private int Scale(int v)
            {
                if (v <= 0) return 0;
                double f = Font.Height / (double)BaseFontHeight;
                return (int)Math.Round(v * Math.Max(1.0, f));
            }
        }

        /// <summary>Chiều cao dòng chữ Segoe UI 9pt ở 96 dpi (mốc thiết kế các kích thước cố định).</summary>
        private const int BaseFontHeight = 15;

        /// <summary>Kích thước thiết kế phóng theo font thật của <paramref name="c"/> (không thu nhỏ).</summary>
        public static int ScaleToFont(Control c, int v) => (int)Math.Round(v * Math.Max(1.0, c.Font.Height / (double)BaseFontHeight));

        /// <summary>
        /// Gọi trong OnLoad: nới chiều cao form cho vừa nội dung <paramref name="root"/> (panel cuộn) nếu chữ to hơn thiết kế,
        /// không vượt vùng làm việc của màn hình; phần còn thiếu thì cuộn.
        /// </summary>
        public static void FitHeight(Form form, ScrollableControl root)
        {
            int need = 0;
            foreach (Control c in root.Controls)
                if (c.Visible && c.Dock == DockStyle.Top) need += c.Height + c.Margin.Vertical;
            int lack = need + root.Padding.Vertical - root.ClientSize.Height;
            if (lack <= 0) return;
            var wa = Screen.FromControl(form).WorkingArea;
            int h = Math.Min(form.Height + lack + 4, wa.Height);
            form.Height = h;
            if (form.Bottom > wa.Bottom) form.Top = Math.Max(wa.Top, wa.Bottom - h);
        }

        /// <summary>Khoảng trống giữa các nhóm xếp Dock = Top.</summary>
        public static Control Gap(int height = 8) => new Panel { Height = height, Dock = DockStyle.Top };

        public static Label Label(string text, bool muted = false) => new Label
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 6, 3),
            Tag = muted ? "muted" : null,
        };

        public static NumericUpDown Number(decimal value, decimal min, decimal max, int decimals, decimal increment)
        {
            var n = new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                DecimalPlaces = decimals,
                Increment = increment,
                Width = 90,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 3, 6, 3),
            };
            n.Value = Math.Max(min, Math.Min(max, value));
            return n;
        }

        public static CheckBox Check(string text, bool value) => new CheckBox
        {
            Text = text,
            Checked = value,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 6, 2),
        };

        public static ComboBox Combo(IEnumerable<string> items, string? selected, int width = 220)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Anchor = AnchorStyles.Left, Margin = new Padding(0, 3, 6, 3) };
            foreach (var i in items) c.Items.Add(i);
            int idx = selected == null ? -1 : c.Items.IndexOf(selected);
            if (idx < 0 && c.Items.Count > 0) idx = 0;
            c.SelectedIndex = idx;
            return c;
        }

        /// <summary>Danh sách mạng cống có ô chọn, kèm nút Chọn hết / Bỏ chọn.</summary>
        public static Control NetworkList(IReadOnlyList<string> networks, ICollection<string>? selected, out CheckedListBox list)
        {
            var l = new CheckedListBox { CheckOnClick = true, Height = 86, MinimumSize = new Size(0, 60), Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle };
            foreach (var n in networks)
                l.Items.Add(n, selected == null || selected.Count == 0 || Contains(selected, n));
            list = l;
            var all = SmallButton("Chọn hết");
            var none = SmallButton("Bỏ chọn");
            all.Click += (s, e) => { for (int i = 0; i < l.Items.Count; i++) l.SetItemChecked(i, true); };
            none.Click += (s, e) => { for (int i = 0; i < l.Items.Count; i++) l.SetItemChecked(i, false); };
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Right, Margin = new Padding(6, 0, 0, 0), WrapContents = false };
            buttons.Controls.Add(all);
            buttons.Controls.Add(none);
            var panel = new Panel { Height = 90, Dock = DockStyle.Top };
            panel.Controls.Add(l);
            panel.Controls.Add(buttons);
            return panel;
        }

        public static List<string> CheckedNetworks(CheckedListBox list, int total)
        {
            var r = new List<string>();
            foreach (var o in list.CheckedItems) r.Add(o.ToString() ?? string.Empty);
            // Chọn hết = gửi danh sách rỗng (mọi mạng, kể cả mạng thêm sau)
            return r.Count == total ? new List<string>() : r;
        }

        public static Button SmallButton(string text) => new Button
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(80, 24),
            Margin = new Padding(0, 0, 0, 4),
        };

        /// <summary>Thanh nút dưới cùng (phải sang trái).</summary>
        public static FlowLayoutPanel ButtonBar(params Button[] buttons)
        {
            var f = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 6, 0, 0),
                WrapContents = false,
            };
            foreach (var b in buttons)
            {
                b.AutoSize = true;
                b.MinimumSize = new Size(96, 28);
                b.Margin = new Padding(6, 0, 0, 0);
                f.Controls.Add(b);
            }
            return f;
        }

        public static double? ParseNullable(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string t = text!.Trim().Replace(',', '.');
            return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : (double?)null;
        }

        public static string Format(double? v) => v.HasValue ? v.Value.ToString("0.###", CultureInfo.InvariantCulture) : string.Empty;

        private static bool Contains(ICollection<string> set, string v)
        {
            foreach (var s in set) if (string.Equals(s, v, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
