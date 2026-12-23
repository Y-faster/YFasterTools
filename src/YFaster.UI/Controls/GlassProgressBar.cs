using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using YFaster.UI.Design;

namespace YFaster.UI.Controls
{
    /// <summary>Thanh tiến trình bo tròn theo token Glass. Value từ 0 đến Maximum.</summary>
    [ToolboxItem(true)]
    public class GlassProgressBar : Control
    {
        private int _value;
        private int _maximum = 100;
        private bool _indeterminate;

        public GlassProgressBar()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint
                   | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.Transparent;
            Size = new Size(200, 8);
        }

        [Category("Glass"), DefaultValue(0)]
        public int Value
        {
            get => _value;
            set { _value = Math.Max(0, Math.Min(_maximum, value)); Invalidate(); }
        }

        /// <summary>Chưa rõ phần trăm: vẽ một đoạn sáng ở giữa (không chạy hiệu ứng vì luồng AutoCAD có thể đang bận).</summary>
        [Category("Glass"), DefaultValue(false)]
        public bool Indeterminate
        {
            get => _indeterminate;
            set { _indeterminate = value; Invalidate(); }
        }

        [Category("Glass"), DefaultValue(100)]
        public int Maximum
        {
            get => _maximum;
            set { _maximum = Math.Max(1, value); if (_value > _maximum) _value = _maximum; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0, 0, Width - 1F, Height - 1F);
            float radius = r.Height / 2F;
            using (var track = GlassRenderer.RoundRect(r, radius))
            using (var br = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
                g.FillPath(br, track);

            float x = r.X, w = r.Width * _value / _maximum;
            if (_indeterminate) { w = r.Width * 0.35F; x = r.X + (r.Width - w) / 2F; }
            if (w < 1F) return;
            var fr = new RectangleF(x, r.Y, Math.Max(w, r.Height), r.Height);
            using (var fill = GlassRenderer.RoundRect(fr, radius))
            using (var br = new LinearGradientBrush(fr, GlassTokens.AccentTop, GlassTokens.AccentBottom, LinearGradientMode.Horizontal))
                g.FillPath(br, fill);
        }
    }
}
