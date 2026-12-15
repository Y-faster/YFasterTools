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
        /// GroupBox cao cố định theo nội dung (không dùng AutoSize của GroupBox vì co giãn sai khi con Dock = Fill).
        /// <paramref name="contentHeight"/> null = chiều cao ưa thích của nội dung (TableLayoutPanel AutoSize).
        /// </summary>
        public static GroupBox Group(string text, Control content, int? contentHeight = null)
        {
            int h = contentHeight ?? content.GetPreferredSize(new Size(540, 0)).Height;
            var g = new GroupBox
            {
                Text = text,
                Dock = DockStyle.Top,
                Padding = new Padding(8, 4, 8, 6),
                Height = h + 30,
            };
            content.Dock = DockStyle.Fill;
            g.Controls.Add(content);
            return g;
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
            var l = new CheckedListBox { CheckOnClick = true, Height = 86, Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle };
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
