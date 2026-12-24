using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using YFaster.UI.Design;

namespace YFaster.UI.Controls
{
    /// <summary>
    /// Dải nút đáy hộp thoại (Graphite, kiểu Windows 11): nền <see cref="GlassTokens.Footer"/> và đường kẻ trên
    /// <see cref="GlassTokens.FooterBorder"/>, tách vùng nhập liệu khỏi hàng nút. Dùng như TableLayoutPanel.
    /// </summary>
    [ToolboxItem(false)]
    public class FooterBar : TableLayoutPanel
    {
        public FooterBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (ThemeHelper.Style != UiStyle.Glass) { base.OnPaintBackground(e); return; }
            using (var br = new SolidBrush(GlassTokens.Footer)) e.Graphics.FillRectangle(br, ClientRectangle);
            using (var pen = new Pen(GlassTokens.FooterBorder)) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }
    }
}
