using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using YFaster.UI.Design;

namespace YFaster.UI.Controls
{
    /// <summary>Khối kính bo góc. Control con nên để BackColor = Transparent (GlassTheme tự đặt) để thấy kính phía sau.</summary>
    [ToolboxItem(true)]
    public class GlassPanel : Panel
    {
        private bool _strong;
        private int _radius = GlassTokens.RadiusCard;

        public GlassPanel()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint
                   | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Padding = new Padding(GlassTokens.Padding);
        }

        /// <summary>Kính đậm (cho vùng nhiều chữ hoặc có bảng).</summary>
        [Category("Glass"), DefaultValue(false)]
        public bool Strong
        {
            get => _strong;
            set { _strong = value; Invalidate(); }
        }

        /// <summary>Bán kính bo góc ở 96 DPI.</summary>
        [Category("Glass"), DefaultValue(GlassTokens.RadiusCard)]
        public int Radius
        {
            get => _radius;
            set { _radius = value < 0 ? 0 : value; Invalidate(); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e); // vẽ phần cha phía sau (nhờ BackColor trong suốt)
            GlassRenderer.PaintGlass(e.Graphics, ClientRectangle, GlassRenderer.Scale(e.Graphics, _radius),
                                     _strong ? GlassTokens.GlassFillStrong : GlassTokens.GlassFill);
        }
    }
}
