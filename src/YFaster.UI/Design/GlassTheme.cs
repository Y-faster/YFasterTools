using System;
using System.Drawing;
using System.Windows.Forms;
using YFaster.UI.Controls;

namespace YFaster.UI.Design
{
    /// <summary>
    /// Áp giao diện Glass Liquid cho cây control WinForms (form, palette UserControl).
    /// Control Glass* tự vẽ; control gốc được đổi màu cho khớp token. Quy ước Tag giữ như ThemeHelper:
    /// "muted" = chữ mờ, "primary" = nút chính, thêm "title" = chữ tiêu đề đậm.
    /// </summary>
    public static class GlassTheme
    {
        // Font tiêu đề theo cỡ chữ của form (to hơn 1,17 lần, đậm), dùng chung theo cỡ, sống suốt phiên AutoCAD (không Dispose).
        private static readonly System.Collections.Generic.Dictionary<float, Font> TitleFonts = new System.Collections.Generic.Dictionary<float, Font>();
        private static Font TitleFont(Font baseFont)
        {
            float size = (float)Math.Round(baseFont.SizeInPoints * GlassTokens.TitleSize / GlassTokens.FontSize, 1);
            lock (TitleFonts)
            {
                if (!TitleFonts.TryGetValue(size, out var f))
                    TitleFonts[size] = f = new Font(baseFont.FontFamily, size, FontStyle.Bold, GraphicsUnit.Point);
                return f;
            }
        }

        public static void Apply(Control root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            root.SuspendLayout();
            try { ApplyOne(root, isRoot: true); }
            finally { root.ResumeLayout(true); }
        }

        private static void ApplyOne(Control c, bool isRoot)
        {
            string tag = c.Tag as string ?? string.Empty;

            switch (c)
            {
                case GlassButton _:
                case GlassProgressBar _:
                case GlassPanel _:
                    break; // tự vẽ theo token
                case DataGridView dgv:
                    ApplyGrid(dgv);
                    break;
                case LinkLabel link:
                    SetTransparent(link);
                    link.ForeColor = GlassTokens.Fore;
                    link.LinkColor = GlassTokens.AccentText;
                    link.ActiveLinkColor = GlassTokens.Fore;
                    link.VisitedLinkColor = GlassTokens.AccentText;
                    break;
                case Label lbl:
                    SetTransparent(lbl);
                    lbl.ForeColor = tag == "muted" ? GlassTokens.Muted : GlassTokens.Fore;
                    if (tag == "title" && !lbl.Font.Bold) lbl.Font = TitleFont(lbl.Font);
                    break;
                case Button btn:
                    ApplyButton(btn, tag == "primary");
                    break;
                case CheckBox chk:
                    SetTransparent(chk);
                    chk.ForeColor = GlassTokens.Fore;
                    break;
                case RadioButton rb:
                    SetTransparent(rb);
                    rb.ForeColor = GlassTokens.Fore;
                    break;
                case TextBoxBase tb:
                    tb.BackColor = GlassTokens.InputBack;
                    tb.ForeColor = GlassTokens.Fore;
                    if (tb.BorderStyle == BorderStyle.Fixed3D) tb.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case UpDownBase ud:
                    ud.BackColor = GlassTokens.InputBack;
                    ud.ForeColor = GlassTokens.Fore;
                    ud.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case ComboBox cb:
                    cb.BackColor = GlassTokens.InputBack;
                    cb.ForeColor = GlassTokens.Fore;
                    cb.FlatStyle = FlatStyle.Flat;
                    break;
                case ListBox lb:
                    lb.BackColor = GlassTokens.InputBack;
                    lb.ForeColor = GlassTokens.Fore;
                    lb.BorderStyle = BorderStyle.None;
                    break;
                case ListView lv:
                    lv.BackColor = GlassTokens.GridBack;
                    lv.ForeColor = GlassTokens.Fore;
                    break;
                case TreeView tv:
                    tv.BackColor = GlassTokens.GridBack;
                    tv.ForeColor = GlassTokens.Fore;
                    tv.LineColor = GlassTokens.GridLine;
                    break;
                case ToolStrip ts:
                    ts.BackColor = GlassTokens.BackdropTop;
                    ts.ForeColor = GlassTokens.Fore;
                    ts.Renderer = new ToolStripProfessionalRenderer(new StripColors()) { RoundedEdges = false };
                    foreach (ToolStripItem item in ts.Items) item.ForeColor = GlassTokens.Fore;
                    break;
                case Form f:
                    // Nền form do YTFormBase vẽ (backdrop); màu này chỉ là màu dự phòng.
                    f.BackColor = GlassTokens.BackdropTop;
                    f.ForeColor = GlassTokens.Fore;
                    break;
                default:
                    // Panel, TableLayoutPanel, FlowLayoutPanel, GroupBox, UserControl (palette), TabPage...
                    if (isRoot && c is UserControl)
                    {
                        // Palette: không có form phía sau, nên UserControl gốc phải tự có nền (GlassHost vẽ backdrop).
                        c.BackColor = GlassTokens.BackdropTop;
                    }
                    else
                    {
                        SetTransparent(c);
                    }
                    c.ForeColor = tag == "muted" ? GlassTokens.Muted : GlassTokens.Fore;
                    break;
            }

            foreach (Control child in c.Controls) ApplyOne(child, isRoot: false);
        }

        /// <summary>Đặt nền trong suốt; control không hỗ trợ thì dùng màu nền kính đặc.</summary>
        private static void SetTransparent(Control c)
        {
            try { c.BackColor = Color.Transparent; }
            catch (ArgumentException) { c.BackColor = GlassTokens.InputBack; }
        }

        private static void ApplyButton(Button btn, bool primary)
        {
            // Nút gốc (form cũ chưa đổi sang GlassButton): phẳng, màu gần nhất với GlassButton.
            btn.FlatStyle = FlatStyle.Flat;
            btn.UseVisualStyleBackColor = false;
            if (primary)
            {
                btn.BackColor = GlassTokens.Accent;
                btn.ForeColor = GlassTokens.AccentFore;
                btn.FlatAppearance.BorderColor = GlassTokens.Accent;
                btn.FlatAppearance.MouseOverBackColor = GlassTokens.AccentTop;
                btn.FlatAppearance.MouseDownBackColor = GlassTokens.AccentBottom;
            }
            else
            {
                btn.BackColor = GlassTokens.InputBack;
                btn.ForeColor = GlassTokens.Fore;
                btn.FlatAppearance.BorderColor = GlassTokens.InputBorder;
                btn.FlatAppearance.MouseOverBackColor = GlassTokens.InputHover;
                btn.FlatAppearance.MouseDownBackColor = GlassTokens.GridSelection;
            }
        }

        private static void ApplyGrid(DataGridView dgv)
        {
            dgv.EnableHeadersVisualStyles = false;
            dgv.BackgroundColor = GlassTokens.GridBack;
            dgv.GridColor = GlassTokens.GridLine;
            dgv.BorderStyle = BorderStyle.None;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;

            var cell = dgv.DefaultCellStyle;
            cell.BackColor = GlassTokens.GridBack;
            cell.ForeColor = GlassTokens.Fore;
            cell.SelectionBackColor = GlassTokens.GridSelection;
            cell.SelectionForeColor = GlassTokens.Fore;

            var alt = dgv.AlternatingRowsDefaultCellStyle;
            alt.BackColor = GlassTokens.GridBackAlt;
            alt.ForeColor = GlassTokens.Fore;
            alt.SelectionBackColor = GlassTokens.GridSelection;
            alt.SelectionForeColor = GlassTokens.Fore;

            var head = dgv.ColumnHeadersDefaultCellStyle;
            head.BackColor = GlassTokens.GridHeader;
            head.ForeColor = GlassTokens.Muted;
            head.SelectionBackColor = GlassTokens.GridHeader;
            head.SelectionForeColor = GlassTokens.Muted;

            var rowHead = dgv.RowHeadersDefaultCellStyle;
            rowHead.BackColor = GlassTokens.GridHeader;
            rowHead.ForeColor = GlassTokens.Muted;
            rowHead.SelectionBackColor = GlassTokens.GridSelection;
            rowHead.SelectionForeColor = GlassTokens.Fore;
        }

        private sealed class StripColors : ProfessionalColorTable
        {
            public StripColors() { UseSystemColors = false; }
            public override Color ToolStripGradientBegin => GlassTokens.BackdropTop;
            public override Color ToolStripGradientMiddle => GlassTokens.BackdropTop;
            public override Color ToolStripGradientEnd => GlassTokens.BackdropTop;
            public override Color ToolStripBorder => GlassTokens.GridLine;
            public override Color ToolStripDropDownBackground => GlassTokens.InputBack;
            public override Color StatusStripGradientBegin => GlassTokens.BackdropBottom;
            public override Color StatusStripGradientEnd => GlassTokens.BackdropBottom;
            public override Color MenuStripGradientBegin => GlassTokens.BackdropTop;
            public override Color MenuStripGradientEnd => GlassTokens.BackdropTop;
            public override Color MenuBorder => GlassTokens.GridLine;
            public override Color MenuItemBorder => GlassTokens.AccentText;
            public override Color MenuItemSelected => GlassTokens.InputHover;
            public override Color MenuItemSelectedGradientBegin => GlassTokens.InputHover;
            public override Color MenuItemSelectedGradientEnd => GlassTokens.InputHover;
            public override Color MenuItemPressedGradientBegin => GlassTokens.InputBack;
            public override Color MenuItemPressedGradientEnd => GlassTokens.InputBack;
            public override Color ImageMarginGradientBegin => GlassTokens.InputBack;
            public override Color ImageMarginGradientMiddle => GlassTokens.InputBack;
            public override Color ImageMarginGradientEnd => GlassTokens.InputBack;
            public override Color ButtonSelectedHighlight => GlassTokens.InputHover;
            public override Color ButtonSelectedGradientBegin => GlassTokens.InputHover;
            public override Color ButtonSelectedGradientMiddle => GlassTokens.InputHover;
            public override Color ButtonSelectedGradientEnd => GlassTokens.InputHover;
            public override Color ButtonSelectedBorder => GlassTokens.AccentText;
            public override Color ButtonPressedGradientBegin => GlassTokens.GridSelection;
            public override Color ButtonPressedGradientMiddle => GlassTokens.GridSelection;
            public override Color ButtonPressedGradientEnd => GlassTokens.GridSelection;
            public override Color SeparatorDark => GlassTokens.GridLine;
            public override Color SeparatorLight => GlassTokens.BackdropTop;
        }
    }
}
