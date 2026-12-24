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
                    TitleFonts[size] = f = GlassRenderer.CreateTitleFont(size);
                return f;
            }
        }

        private static bool IsTitleFont(Font f)
        {
            foreach (var n in GlassTokens.TitleFamilies) if (string.Equals(f.Name, n, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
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
            if (tag == "swatch") return; // ô màu mẫu (ACI): giữ nguyên màu dữ liệu

            switch (c)
            {
                case GlassButton _:
                case GlassProgressBar _:
                case GlassPanel _:
                    break; // tự vẽ theo token
                case PropertyGrid pg:
                    pg.BackColor = GlassTokens.Layer1;
                    pg.ViewBackColor = GlassTokens.InputBack;
                    pg.ViewForeColor = GlassTokens.Fore;
                    pg.HelpBackColor = GlassTokens.Layer1;
                    pg.HelpForeColor = GlassTokens.Muted;
                    pg.LineColor = GlassTokens.GridHeader;
                    pg.CategoryForeColor = GlassTokens.Fore;
                    pg.CommandsBackColor = GlassTokens.Layer1;
                    pg.CommandsForeColor = GlassTokens.Fore;
#if !YT_MONO // các màu dưới có từ .NET Framework 4.7.2 (mọi target của plugin đều có); harness Mono trên cloud thì không
                    pg.ViewBorderColor = GlassTokens.InputBorder;
                    pg.HelpBorderColor = GlassTokens.Layer1Border;
                    pg.CategorySplitterColor = GlassTokens.Layer1Border;
                    pg.SelectedItemWithFocusBackColor = GlassTokens.GridSelection;
                    pg.SelectedItemWithFocusForeColor = GlassTokens.Fore;
                    pg.DisabledItemForeColor = GlassTokens.Disabled;
#endif
                    return; // không đi vào control con nội bộ của PropertyGrid
                case DataGridView dgv:
                    ApplyGrid(dgv);
                    SelectionBar.Attach(dgv);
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
                    if (tag == "title" && !lbl.Font.Bold && !IsTitleFont(lbl.Font)) lbl.Font = TitleFont(lbl.Font);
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
                    // Viền gốc của TextBox không đổi màu được: bỏ viền, khung do InputFrames vẽ trên control cha.
                    if (tb.BorderStyle != BorderStyle.None && !(tb.Parent is UpDownBase)) { tb.BorderStyle = BorderStyle.None; InputFrames.Attach(tb); EnsureFrameMargin(tb); }
                    break;
                case UpDownBase ud:
                    ud.BackColor = GlassTokens.InputBack;
                    ud.ForeColor = GlassTokens.Fore;
                    ud.BorderStyle = BorderStyle.None;
                    InputFrames.Attach(ud);
                    EnsureFrameMargin(ud);
                    break;
                case ComboBox cb:
                    cb.BackColor = GlassTokens.InputBack;
                    cb.ForeColor = GlassTokens.Fore;
                    cb.FlatStyle = FlatStyle.Flat;
                    InputFrames.Attach(cb);
                    EnsureFrameMargin(cb);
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
                    if (c is TabPage page)
                    {
                        // Windows: TabPage.UseVisualStyleBackColor = true (mặc định) bỏ qua BackColor, luôn vẽ nền trắng của theme.
                        page.UseVisualStyleBackColor = false;
                        // TabPage trong suốt sẽ lộ màu hệ thống (sáng) của TabControl gốc: dùng nền đặc tối.
                        c.BackColor = GlassTokens.Plate;
                    }
                    else if (isRoot && c is UserControl)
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

        /// <summary>Khung ô nhập vẽ lấn ra ngoài 4 px: lề tối thiểu 4 để hai khung kề nhau không chạm.</summary>
        private static void EnsureFrameMargin(Control c)
        {
            var m = c.Margin;
            c.Margin = new Padding(Math.Max(4, m.Left), Math.Max(4, m.Top), Math.Max(4, m.Right), Math.Max(4, m.Bottom));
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
                btn.FlatAppearance.MouseOverBackColor = GlassTokens.AccentHover;
                btn.FlatAppearance.MouseDownBackColor = GlassTokens.AccentPressed;
            }
            else
            {
                btn.BackColor = GlassTokens.Secondary;
                btn.ForeColor = GlassTokens.Fore;
                btn.FlatAppearance.BorderColor = GlassTokens.InputBorder;
                btn.FlatAppearance.MouseOverBackColor = GlassTokens.SecondaryHover;
                btn.FlatAppearance.MouseDownBackColor = GlassTokens.SecondaryPressed;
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

        /// <summary>
        /// Khung ô nhập (review 24/12, lỗi T1): ô nhập #23272D trên thẻ kính chỉ 1,10:1 nên phải có viền ≥ 3:1,
        /// và viền focus 2 px khi đang gõ. Vẽ trên control cha (trong lề 3 px của ô), không bọc thêm control.
        /// </summary>
        internal static class InputFrames
        {
            private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> Hooked =
                new System.Runtime.CompilerServices.ConditionalWeakTable<Control, object>();

            public static void Attach(Control input)
            {
                if (Hooked.TryGetValue(input, out _)) return;
                Hooked.Add(input, new object());
                input.Enter += (s, e) => InvalidateFrame(input);
                input.Leave += (s, e) => InvalidateFrame(input);
                input.LocationChanged += (s, e) => input.Parent?.Invalidate();
                input.SizeChanged += (s, e) => input.Parent?.Invalidate();
                input.VisibleChanged += (s, e) => input.Parent?.Invalidate();
                input.EnabledChanged += (s, e) => InvalidateFrame(input);
                input.ParentChanged += (s, e) => HookParent(input.Parent);
                HookParent(input.Parent);
            }

            private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> Parents =
                new System.Runtime.CompilerServices.ConditionalWeakTable<Control, object>();

            private static void HookParent(Control? parent)
            {
                if (parent == null || Parents.TryGetValue(parent, out _)) return;
                Parents.Add(parent, new object());
                parent.Paint += PaintFrames;
            }

            private static void InvalidateFrame(Control input)
            {
                if (input.Parent == null) return;
                var r = input.Bounds;
                r.Inflate(4, 4);
                input.Parent.Invalidate(r);
            }

            private static void PaintFrames(object? sender, PaintEventArgs e)
            {
                if (!(sender is Control parent)) return;
                var g = e.Graphics;
                var old = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                foreach (Control c in parent.Controls)
                {
                    if (!c.Visible || !Hooked.TryGetValue(c, out _)) continue;
                    bool focus = c.ContainsFocus;
                    var r = new RectangleF(c.Left - 3.5F, c.Top - 3.5F, c.Width + 6F, c.Height + 6F);
                    using (var path = GlassRenderer.RoundRect(r, GlassRenderer.Scale(g, GlassTokens.RadiusInput)))
                    {
                        using (var br = new SolidBrush(c.Enabled ? GlassTokens.InputBack : GlassTokens.Layer1)) g.FillPath(br, path);
                        // Graphite (kiểu Fluent): viền 1 px ≥ 3:1; đang gõ thì viền cam và gạch đáy 2 px.
                        var color = !c.Enabled ? GlassTokens.Layer1Border : focus ? GlassTokens.FocusRing : GlassTokens.InputBorder;
                        using (var pen = new Pen(color, 1F)) g.DrawPath(pen, path);
                    }
                    if (focus && c.Enabled)
                    {
                        float rad = GlassRenderer.Scale(g, GlassTokens.RadiusInput);
                        using (var pen = new Pen(GlassTokens.FocusRing, 2F))
                            g.DrawLine(pen, r.Left + rad / 2F, r.Bottom - 0.5F, r.Right - rad / 2F, r.Bottom - 0.5F);
                    }
                }
                g.SmoothingMode = old;
            }
        }

        /// <summary>Vạch nhấn 3 px bên trái dòng đang chọn của bảng (nền chọn tối chỉ 1,33:1 so với dòng thường).</summary>
        internal static class SelectionBar
        {
            private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DataGridView, object> Hooked =
                new System.Runtime.CompilerServices.ConditionalWeakTable<DataGridView, object>();

            public static void Attach(DataGridView dgv)
            {
                if (Hooked.TryGetValue(dgv, out _)) return;
                Hooked.Add(dgv, new object());
                dgv.RowPostPaint += (s, e) =>
                {
                    if (!dgv.Rows[e.RowIndex].Selected) return;
                    int w = GlassRenderer.Scale(e.Graphics, 3);
                    using (var br = new SolidBrush(GlassTokens.SelectionBar))
                        e.Graphics.FillRectangle(br, e.RowBounds.Left, e.RowBounds.Top, w, e.RowBounds.Height);
                };
            }
        }
    }
}
