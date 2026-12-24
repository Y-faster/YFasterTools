using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace YFaster.UI.Design
{
    /// <summary>
    /// UserControl gốc cho palette (PaletteSet) theo Glass Liquid: tự vẽ backdrop vì palette không có form YFaster phía sau.
    /// Palette của mỗi bộ môn kế thừa lớp này rồi gọi <see cref="GlassTheme.Apply"/> sau InitializeComponent.
    /// </summary>
    [ToolboxItem(false)]
    public class GlassHost : UserControl
    {
        public GlassHost()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = GlassTokens.BackdropTop;
            ForeColor = GlassTokens.Fore;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            GlassRenderer.PaintBackdrop(e.Graphics, ClientRectangle, ref _backdrop);
        }

        private Bitmap? _backdrop;

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _backdrop?.Dispose(); _backdrop = null; }
            base.Dispose(disposing);
        }
    }
}
