using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using YFaster.UI.Design;

namespace YFaster.UI.Controls
{
    /// <summary>Kiểu nút Glass.</summary>
    public enum GlassButtonKind
    {
        /// <summary>Nút phụ: kính trong, viền sáng.</summary>
        Secondary,
        /// <summary>Nút chính: gradient màu nhấn. Mỗi hộp thoại chỉ một nút chính.</summary>
        Primary,
        /// <summary>Nút chìm: không nền, chỉ hiện khi rê chuột.</summary>
        Subtle,
    }

    /// <summary>Nút bo góc tự vẽ theo token Glass Liquid. Dùng như Button thường (Click, DialogResult, AcceptButton).</summary>
    [ToolboxItem(true)]
    public class GlassButton : Button
    {
        private GlassButtonKind _kind;
        private bool _hover;
        private bool _pressed;

        public GlassButton()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint
                   | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            ForeColor = GlassTokens.Fore;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            // Tự giãn theo chữ (máy phóng to chữ 125% không bị cắt), tối thiểu 88 × 32.
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowOnly;
            MinimumSize = new Size(88, GlassTokens.ButtonHeight);
            Padding = new Padding(10, 0, 10, 0);
        }

        /// <summary>Cỡ theo chữ một dòng (không để Button tự ngắt dòng làm nút cao vọt khi chữ to).</summary>
        public override Size GetPreferredSize(Size proposedSize)
        {
            var text = TextRenderer.MeasureText(string.IsNullOrEmpty(Text) ? " " : Text, Font, Size.Empty, TextFormatFlags.SingleLine);
            int w = text.Width + Padding.Horizontal + 8 + (Image != null ? Image.Width + 6 : 0);
            int h = Math.Max(GlassTokens.ButtonHeight, text.Height + 12);
            return new Size(Math.Max(MinimumSize.Width, w), Math.Max(MinimumSize.Height, h));
        }

        [Category("Glass"), DefaultValue(GlassButtonKind.Secondary)]
        public GlassButtonKind Kind
        {
            get => _kind;
            set { _kind = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            base.OnPaintBackground(e); // nền cha phía sau
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var r = new RectangleF(0.5F, 0.5F, Width - 1F, Height - 1F);
            int radius = GlassRenderer.Scale(g, GlassTokens.RadiusButton);
            Color text;
            using (var path = GlassRenderer.RoundRect(r, radius))
            {
                bool primary = _kind == GlassButtonKind.Primary && Enabled;
                Color fill, border;
                if (primary)
                {
                    // Graphite: cam sáng chữ tối (tối) / cam đậm chữ trắng (sáng); rê chuột/nhấn giữ chữ ≥ 4,5:1.
                    fill = _pressed ? GlassTokens.AccentPressed : (_hover ? GlassTokens.AccentHover : GlassTokens.Accent);
                    border = fill;
                    text = GlassTokens.AccentFore;
                }
                else if (_kind == GlassButtonKind.Subtle)
                {
                    fill = _pressed ? GlassTokens.SecondaryPressed : (_hover ? GlassTokens.SecondaryHover : Color.Transparent);
                    border = Color.Transparent;
                    text = GlassTokens.Fore;
                }
                else
                {
                    fill = _pressed ? GlassTokens.SecondaryPressed : (_hover ? GlassTokens.SecondaryHover : GlassTokens.Secondary);
                    border = GlassTokens.InputBorder; // viền ≥ 3:1 với thẻ
                    text = GlassTokens.Fore;
                }
                if (fill.A > 0) using (var br = new SolidBrush(fill)) g.FillPath(br, path);

                if (Focused && ShowFocusCues)
                {
                    // Vòng focus 2 px; nút chính có thêm đường 1 px màu thẻ bên trong để tách vòng khỏi nền cam.
                    using (var pen = new Pen(GlassTokens.FocusRing, 2F))
                    using (var fp = GlassRenderer.RoundRect(RectangleF.Inflate(r, -0.5F, -0.5F), radius))
                        g.DrawPath(pen, fp);
                    if (primary)
                        using (var pen = new Pen(GlassTokens.Layer1, 1F))
                        using (var ip = GlassRenderer.RoundRect(RectangleF.Inflate(r, -2F, -2F), Math.Max(1, radius - 2)))
                            g.DrawPath(pen, ip);
                }
                else if (border.A > 0)
                    using (var pen = new Pen(border)) g.DrawPath(pen, path);
            }

            if (!Enabled) text = GlassTokens.Disabled;
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                      | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            if (!ShowKeyboardCues) flags |= TextFormatFlags.HidePrefix;

            var content = Rectangle.Inflate(ClientRectangle, -GlassRenderer.Scale(g, 10), 0);
            if (Image != null)
            {
                int gap = GlassRenderer.Scale(g, 6);
                var ts = TextRenderer.MeasureText(g, Text, Font, content.Size, flags);
                int total = Image.Width + (string.IsNullOrEmpty(Text) ? 0 : gap + ts.Width);
                int x = content.X + Math.Max(0, (content.Width - total) / 2);
                g.DrawImage(Image, x, (Height - Image.Height) / 2, Image.Width, Image.Height);
                content = new Rectangle(x + Image.Width + gap, 0, Math.Max(0, content.Right - x - Image.Width - gap), Height);
                flags = (flags & ~TextFormatFlags.HorizontalCenter) | TextFormatFlags.Left;
            }
            TextRenderer.DrawText(g, Text, _kind == GlassButtonKind.Primary ? BoldFont : Font, content, text, flags);
        }

        // Font đậm tạo một lần theo Font hiện tại (không tạo mới mỗi lần vẽ).
        private Font? _bold;
        private Font BoldFont => _bold ?? (_bold = new Font(Font, FontStyle.Bold));

        protected override void OnFontChanged(EventArgs e)
        {
            _bold?.Dispose();
            _bold = null;
            base.OnFontChanged(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _bold?.Dispose(); _bold = null; }
            base.Dispose(disposing);
        }
    }
}
