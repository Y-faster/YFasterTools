using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using YFaster.UI.Design;

namespace YFaster.UI.Controls
{
    /// <summary>
    /// TabControl tự vẽ theo token Graphite: dải tab cùng màu nền, thẻ chọn có gạch đáy 2 px màu nhấn,
    /// không có khung trắng 3D của TabControl gốc (Windows luôn vẽ dải tab và khung bằng màu hệ thống sáng).
    /// Bấm chọn tab, phím Ctrl+Tab vẫn do control gốc xử lý.
    /// </summary>
    [ToolboxItem(true)]
    public class GlassTabControl : TabControl
    {
        private int _hot = -1;

        public GlassTabControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Padding = new Point(12, 5);
        }

        /// <summary>Vùng trang: sát hai bên và đáy, ngay dưới dải tab (bỏ khung 4 px của control gốc).</summary>
        public override Rectangle DisplayRectangle
        {
            get
            {
                int top = StripHeight + 1;
                return new Rectangle(0, top, Math.Max(0, Width), Math.Max(0, Height - top));
            }
        }

        private int StripHeight
        {
            get
            {
                if (TabCount == 0) return ItemSize.Height + 4;
                var r = GetTabRect(0);
                return Math.Max(r.Bottom, ItemSize.Height) + 2;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hot = -1;
            for (int i = 0; i < TabCount; i++) if (GetTabRect(i).Contains(e.Location)) { hot = i; break; }
            if (hot != _hot) { _hot = hot; Invalidate(new Rectangle(0, 0, Width, StripHeight + 1)); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hot != -1) { _hot = -1; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            Invalidate();
            base.OnSelectedIndexChanged(e);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Nền vẽ trong OnPaint (tránh nhấp nháy).
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int strip = StripHeight;
            using (var back = new SolidBrush(GlassTokens.Layer0)) g.FillRectangle(back, 0, 0, Width, strip + 1);
            using (var page = new SolidBrush(GlassTokens.Plate)) g.FillRectangle(page, 0, strip + 1, Width, Math.Max(0, Height - strip - 1));
            using (var line = new Pen(GlassTokens.Layer1Border)) g.DrawLine(line, 0, strip, Width, strip);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            int radius = GlassRenderer.Scale(g, GlassTokens.RadiusControl);
            int bar = Math.Max(2, GlassRenderer.Scale(g, 2));
            for (int i = 0; i < TabCount; i++)
            {
                var r = GetTabRect(i);
                r = new Rectangle(r.X + 1, r.Y + 2, r.Width - 2, strip - r.Y - 4);
                bool selected = i == SelectedIndex;
                if (!selected && i == _hot)
                {
                    using (var hover = new SolidBrush(GlassTokens.SecondaryHover))
                    using (var path = GlassRenderer.RoundRect(r, radius))
                        g.FillPath(hover, path);
                }
                var font = selected ? BoldFont : Font;
                var color = !Enabled ? GlassTokens.Disabled : selected ? GlassTokens.Fore : GlassTokens.Muted;
                TextRenderer.DrawText(g, TabPages[i].Text, font, r, color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.HidePrefix);
                if (selected)
                {
                    int w = Math.Max(16, r.Width - 2 * GlassRenderer.Scale(g, 10));
                    var ul = new Rectangle(r.X + (r.Width - w) / 2, strip - bar, w, bar);
                    using (var accent = new SolidBrush(GlassTokens.Accent)) g.FillRectangle(accent, ul);
                }
            }
        }

        private Font? _boldFont;
        private Font BoldFont => _boldFont ??= new Font(Font, FontStyle.Bold);

        protected override void OnFontChanged(EventArgs e)
        {
            _boldFont?.Dispose();
            _boldFont = null;
            base.OnFontChanged(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _boldFont?.Dispose(); _boldFont = null; }
            base.Dispose(disposing);
        }
    }
}
