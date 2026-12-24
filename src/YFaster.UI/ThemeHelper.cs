using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YFaster.UI
{
    /// <summary>
    /// Tô màu sáng/tối gần giống AutoCAD cho cây control WinForms.
    /// Phía AutoCAD gán <see cref="IsDark"/> theo biến hệ thống COLORTHEME (0 = tối, 1 = sáng) trước khi mở form.
    /// Quy ước Tag (đặt được trong Designer): "muted" = chữ mờ (phụ đề, ghi chú), "primary" = nút chính màu nhấn.
    /// </summary>
    public static class ThemeHelper
    {
        /// <summary>
        /// Kiểu giao diện chung. Mặc định <see cref="UiStyle.Glass"/> (Yan chọn phương án A ngày 2026-12-17);
        /// <see cref="UiStyle.AutoCad"/> giữ kiểu cũ theo màu AutoCAD (dùng khi cần so sánh hoặc máy yếu).
        /// </summary>
        public static UiStyle Style { get; set; } = UiStyle.Glass;

        /// <summary>Theme hiện tại; mặc định tối như AutoCAD.</summary>
        public static bool IsDark
        {
            get => _isDark;
            set
            {
                if (_isDark == value) return;
                _isDark = value;
                ThemeChanged?.Invoke(null, EventArgs.Empty);
            }
        }
        private static bool _isDark = true;

        /// <summary>
        /// Báo khi theme sáng/tối đổi (COLORTHEME đổi lúc form/palette đang mở). <see cref="Forms.YTFormBase"/> và
        /// <see cref="Design.GlassHost"/> tự đăng ký để áp lại màu; gọi trên luồng UI của AutoCAD.
        /// </summary>
        public static event EventHandler? ThemeChanged;

        /// <summary>Màu nhấn: cam đất KCAD khi Glass, xanh AutoCAD khi kiểu cũ. Dùng cho nút chính, icon.</summary>
        public static Color Accent => Style == UiStyle.Glass ? Design.GlassTokens.Accent : Color.FromArgb(0x1E, 0x88, 0xE5);

        // Màu theo nghĩa: form bộ môn dùng các màu này, KHÔNG viết Color.<Tên> hay SystemColors (test SourceRulesTests chặn).
        /// <summary>Chữ chính.</summary>
        public static Color Fore => Style == UiStyle.Glass ? Design.GlassTokens.Fore : Current.Fore;
        /// <summary>Chữ phụ, chú thích.</summary>
        public static Color Muted => Style == UiStyle.Glass ? Design.GlassTokens.Muted : Current.Muted;
        /// <summary>Trạng thái đạt.</summary>
        public static Color Ok => Style == UiStyle.Glass ? Design.GlassTokens.Ok : (IsDark ? Color.FromArgb(0x4A, 0xDE, 0x80) : Color.FromArgb(0x15, 0x80, 0x3D));
        /// <summary>Trạng thái cảnh báo, làm một phần.</summary>
        public static Color Warn => Style == UiStyle.Glass ? Design.GlassTokens.Warn : (IsDark ? Color.FromArgb(0xFB, 0xBF, 0x24) : Color.FromArgb(0xA1, 0x62, 0x07));
        /// <summary>Trạng thái lỗi.</summary>
        public static Color Danger => Style == UiStyle.Glass ? Design.GlassTokens.Danger : (IsDark ? Color.FromArgb(0xF8, 0x71, 0x71) : Color.FromArgb(0xB9, 0x1C, 0x1C));

        // Bảng màu tối: nền form #3B4453, nền ô/ô nhập #2B313B, chữ #F0F0F0.
        private static readonly Palette Dark = new Palette(
            back: Color.FromArgb(0x3B, 0x44, 0x53),
            surface: Color.FromArgb(0x2B, 0x31, 0x3B),
            surfaceAlt: Color.FromArgb(0x31, 0x38, 0x43),
            fore: Color.FromArgb(0xF0, 0xF0, 0xF0),
            muted: Color.FromArgb(0xAE, 0xB6, 0xC2),
            header: Color.FromArgb(0x33, 0x3A, 0x46),
            grid: Color.FromArgb(0x4A, 0x53, 0x62),
            button: Color.FromArgb(0x4A, 0x54, 0x66),
            buttonBorder: Color.FromArgb(0x5E, 0x68, 0x7A),
            link: Color.FromArgb(0x64, 0xB5, 0xF6),
            linkActive: Color.FromArgb(0x90, 0xCA, 0xF9),
            linkVisited: Color.FromArgb(0xB3, 0x9D, 0xDB));

        // Bảng màu sáng: nền #F5F6F7, chữ #1F1F1F.
        private static readonly Palette Light = new Palette(
            back: Color.FromArgb(0xF5, 0xF6, 0xF7),
            surface: Color.White,
            surfaceAlt: Color.FromArgb(0xF7, 0xF9, 0xFB),
            fore: Color.FromArgb(0x1F, 0x1F, 0x1F),
            muted: Color.FromArgb(0x5F, 0x66, 0x70),
            header: Color.FromArgb(0xE6, 0xE8, 0xEB),
            grid: Color.FromArgb(0xD5, 0xD9, 0xDF),
            button: Color.FromArgb(0xE9, 0xEB, 0xEE),
            buttonBorder: Color.FromArgb(0xB8, 0xBE, 0xC6),
            link: Color.FromArgb(0x15, 0x65, 0xC0),
            linkActive: Color.FromArgb(0x0D, 0x47, 0xA1),
            linkVisited: Color.FromArgb(0x6A, 0x1B, 0x9A));

        private static Palette Current => IsDark ? Dark : Light;

        /// <summary>Tô màu đệ quy từ <paramref name="root"/> xuống mọi control con.</summary>
        public static void Apply(Control root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (Style == UiStyle.Glass)
            {
                Design.GlassTheme.Apply(root);
                if (root is Form gf && gf.IsHandleCreated) ApplyTitleBar(gf);
                return;
            }
            var p = Current;
            root.SuspendLayout();
            try
            {
                ApplyOne(root, p);
            }
            finally
            {
                root.ResumeLayout(true);
            }
            if (root is Form f && f.IsHandleCreated) ApplyTitleBar(f);
        }

        private static void ApplyOne(Control c, Palette p)
        {
            string tag = c.Tag as string ?? string.Empty;

            // Thứ tự kiểm tra quan trọng: lớp con (LinkLabel) phải đứng trước lớp cha (Label).
            switch (c)
            {
                case DataGridView dgv:
                    ApplyGrid(dgv, p);
                    break;
                case LinkLabel link:
                    link.BackColor = Color.Transparent;
                    link.ForeColor = p.Fore;
                    link.LinkColor = p.Link;
                    link.ActiveLinkColor = p.LinkActive;
                    link.VisitedLinkColor = p.LinkVisited;
                    break;
                case Label lbl:
                    lbl.BackColor = Color.Transparent;
                    lbl.ForeColor = tag == "muted" ? p.Muted : p.Fore;
                    break;
                case Button btn:
                    ApplyButton(btn, p, tag == "primary");
                    break;
                case TextBoxBase tb:
                    tb.BackColor = p.Surface;
                    tb.ForeColor = p.Fore;
                    if (IsDark && tb.BorderStyle == BorderStyle.Fixed3D) tb.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case UpDownBase ud:
                    // NumericUpDown, DomainUpDown.
                    ud.BackColor = p.Surface;
                    ud.ForeColor = p.Fore;
                    break;
                case ComboBox cb:
                    cb.BackColor = p.Surface;
                    cb.ForeColor = p.Fore;
                    cb.FlatStyle = IsDark ? FlatStyle.Flat : FlatStyle.Standard;
                    break;
                case ListBox lb:
                    lb.BackColor = p.Surface;
                    lb.ForeColor = p.Fore;
                    break;
                case ListView lv:
                    lv.BackColor = p.Surface;
                    lv.ForeColor = p.Fore;
                    break;
                case TreeView tv:
                    tv.BackColor = p.Surface;
                    tv.ForeColor = p.Fore;
                    tv.LineColor = p.Grid;
                    break;
                case CheckBox chk:
                    chk.BackColor = Color.Transparent;
                    chk.ForeColor = p.Fore;
                    break;
                case RadioButton rb:
                    rb.BackColor = Color.Transparent;
                    rb.ForeColor = p.Fore;
                    break;
                case ToolStrip ts:
                    // Gồm cả StatusStrip, MenuStrip.
                    ApplyToolStrip(ts, p);
                    break;
                default:
                    // Form, Panel, TableLayoutPanel, FlowLayoutPanel, GroupBox, UserControl, TabPage...
                    c.BackColor = p.Back;
                    c.ForeColor = tag == "muted" ? p.Muted : p.Fore;
                    break;
            }

            foreach (Control child in c.Controls) ApplyOne(child, p);
        }

        private static void ApplyButton(Button btn, Palette p, bool primary)
        {
            if (primary)
            {
                btn.FlatStyle = FlatStyle.Flat;
                btn.UseVisualStyleBackColor = false;
                btn.BackColor = Accent;
                btn.ForeColor = Color.White;
                btn.FlatAppearance.BorderColor = Accent;
                btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(Accent, 0.15f);
                btn.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(Accent, 0.05f);
                return;
            }

            if (IsDark)
            {
                // Nút 3D chuẩn của Windows luôn sáng, nên ở theme tối dùng Flat.
                btn.FlatStyle = FlatStyle.Flat;
                btn.UseVisualStyleBackColor = false;
                btn.BackColor = p.Button;
                btn.ForeColor = p.Fore;
                btn.FlatAppearance.BorderColor = p.ButtonBorder;
                btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(p.Button, 0.25f);
                btn.FlatAppearance.MouseDownBackColor = Accent;
            }
            else
            {
                btn.FlatStyle = FlatStyle.Standard;
                btn.BackColor = SystemColors.Control;
                btn.UseVisualStyleBackColor = true;
                btn.ForeColor = p.Fore;
            }
        }

        private static void ApplyGrid(DataGridView dgv, Palette p)
        {
            dgv.EnableHeadersVisualStyles = false;
            dgv.BackgroundColor = p.Surface;
            dgv.GridColor = p.Grid;
            dgv.BorderStyle = BorderStyle.None;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            dgv.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;

            var cell = dgv.DefaultCellStyle;
            cell.BackColor = p.Surface;
            cell.ForeColor = p.Fore;
            cell.SelectionBackColor = Accent;
            cell.SelectionForeColor = Color.White;

            var alt = dgv.AlternatingRowsDefaultCellStyle;
            alt.BackColor = p.SurfaceAlt;
            alt.ForeColor = p.Fore;
            alt.SelectionBackColor = Accent;
            alt.SelectionForeColor = Color.White;

            // Header không đổi màu khi chọn (tránh header bị tô xanh như dòng).
            var head = dgv.ColumnHeadersDefaultCellStyle;
            head.BackColor = p.Header;
            head.ForeColor = p.Fore;
            head.SelectionBackColor = p.Header;
            head.SelectionForeColor = p.Fore;

            var rowHead = dgv.RowHeadersDefaultCellStyle;
            rowHead.BackColor = p.Header;
            rowHead.ForeColor = p.Fore;
            rowHead.SelectionBackColor = Accent;
            rowHead.SelectionForeColor = Color.White;
        }

        private static void ApplyToolStrip(ToolStrip ts, Palette p)
        {
            ts.BackColor = p.Back;
            ts.ForeColor = p.Fore;
            ts.Renderer = new ToolStripProfessionalRenderer(new StripColors(p)) { RoundedEdges = false };
            foreach (ToolStripItem item in ts.Items)
            {
                item.ForeColor = p.Fore;
                if (item is ToolStripDropDownItem dd)
                {
                    foreach (ToolStripItem sub in dd.DropDownItems) sub.ForeColor = p.Fore;
                }
            }
        }

        /// <summary>
        /// Thanh tiêu đề tối (Windows 10 1809+ / Windows 11). Bỏ qua lặng lẽ trên hệ điều hành không hỗ trợ.
        /// </summary>
        /// <summary>Đặt thanh tiêu đề tối/màu Glass. Trả false khi Windows không nhận màu viền (Windows 10) để form tự vẽ viền.</summary>
        internal static bool ApplyTitleBar(Form form)
        {
            bool border = Style != UiStyle.Glass;
            try
            {
                int on = IsDark ? 1 : 0;
                // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (bản mới), 19 = giá trị cũ trước Windows 10 20H1.
                if (DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref on, sizeof(int));

                if (Style == UiStyle.Glass)
                {
                    // Chỉ có tác dụng trên Windows 11 (build 22000+); Windows 10 trả lỗi và bỏ qua.
                    int round = 2; // DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2
                    DwmSetWindowAttribute(form.Handle, 33, ref round, sizeof(int));
                    int caption = ToColorRef(Design.GlassTokens.BackdropTop); // DWMWA_CAPTION_COLOR = 35
                    DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
                    int borderColor = ToColorRef(Design.GlassTokens.WindowBorder); // DWMWA_BORDER_COLOR = 34
                    border = DwmSetWindowAttribute(form.Handle, 34, ref borderColor, sizeof(int)) == 0;
                }
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return border;
        }

        /// <summary>COLORREF của Win32: 0x00BBGGRR.</summary>
        private static int ToColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        /// <summary>Bộ màu của một theme.</summary>
        private sealed class Palette
        {
            public Palette(Color back, Color surface, Color surfaceAlt, Color fore, Color muted, Color header,
                           Color grid, Color button, Color buttonBorder, Color link, Color linkActive, Color linkVisited)
            {
                Back = back; Surface = surface; SurfaceAlt = surfaceAlt; Fore = fore; Muted = muted; Header = header;
                Grid = grid; Button = button; ButtonBorder = buttonBorder;
                Link = link; LinkActive = linkActive; LinkVisited = linkVisited;
            }

            public Color Back { get; }
            public Color Surface { get; }
            public Color SurfaceAlt { get; }
            public Color Fore { get; }
            public Color Muted { get; }
            public Color Header { get; }
            public Color Grid { get; }
            public Color Button { get; }
            public Color ButtonBorder { get; }
            public Color Link { get; }
            public Color LinkActive { get; }
            public Color LinkVisited { get; }
        }

        /// <summary>Bảng màu phẳng cho ToolStrip/StatusStrip/MenuStrip (bỏ gradient sáng mặc định).</summary>
        private sealed class StripColors : ProfessionalColorTable
        {
            private readonly Palette _p;
            public StripColors(Palette p) { _p = p; UseSystemColors = false; }

            public override Color ToolStripGradientBegin => _p.Back;
            public override Color ToolStripGradientMiddle => _p.Back;
            public override Color ToolStripGradientEnd => _p.Back;
            public override Color ToolStripBorder => _p.Grid;
            public override Color ToolStripDropDownBackground => _p.Surface;
            public override Color StatusStripGradientBegin => _p.Back;
            public override Color StatusStripGradientEnd => _p.Back;
            public override Color MenuStripGradientBegin => _p.Back;
            public override Color MenuStripGradientEnd => _p.Back;
            public override Color MenuBorder => _p.Grid;
            public override Color MenuItemBorder => Accent;
            public override Color MenuItemSelected => _p.Button;
            public override Color MenuItemSelectedGradientBegin => _p.Button;
            public override Color MenuItemSelectedGradientEnd => _p.Button;
            public override Color MenuItemPressedGradientBegin => _p.Surface;
            public override Color MenuItemPressedGradientEnd => _p.Surface;
            public override Color ImageMarginGradientBegin => _p.Surface;
            public override Color ImageMarginGradientMiddle => _p.Surface;
            public override Color ImageMarginGradientEnd => _p.Surface;
            public override Color ButtonSelectedHighlight => _p.Button;
            public override Color ButtonSelectedGradientBegin => _p.Button;
            public override Color ButtonSelectedGradientMiddle => _p.Button;
            public override Color ButtonSelectedGradientEnd => _p.Button;
            public override Color ButtonSelectedBorder => Accent;
            public override Color ButtonPressedGradientBegin => Accent;
            public override Color ButtonPressedGradientMiddle => Accent;
            public override Color ButtonPressedGradientEnd => Accent;
            public override Color SeparatorDark => _p.Grid;
            public override Color SeparatorLight => _p.Back;
            public override Color GripDark => _p.Grid;
            public override Color GripLight => _p.Back;
        }
    }

    /// <summary>Kiểu giao diện chung của plugin.</summary>
    public enum UiStyle
    {
        /// <summary>Glass Liquid: nền gradient, khối kính bán trong suốt, nhấn xanh ngọc.</summary>
        Glass,
        /// <summary>Kiểu cũ: phẳng, theo màu sáng/tối của AutoCAD.</summary>
        AutoCad,
    }
}
