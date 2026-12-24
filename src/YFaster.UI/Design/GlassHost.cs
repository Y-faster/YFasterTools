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
        private bool _themed;

        /// <summary>
        /// Áp lại theme khi palette hiện lần đầu (sau khi AutoCAD gắn control vào PaletteSet). Thử trên Civil 3D 24/12:
        /// áp trong constructor không đủ, nội dung tab vẫn theo màu hệ thống (nền trắng, chữ đen),
        /// trong khi nền tự vẽ của GlassHost vẫn tối.
        /// </summary>
        protected override void OnVisibleChanged(System.EventArgs e)
        {
            base.OnVisibleChanged(e);
            // Áp lại mỗi lần palette hiện: AutoCAD có thể tô lại màu control con khi gắn/hiện PaletteSet.
            if (!Visible || !IsHandleCreated) return;
            _themed = true;
            BeginInvoke(new System.Action(() => { ThemeHelper.Apply(this); Invalidate(true); }));
        }

        protected override void OnHandleCreated(System.EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemeHelper.ThemeChanged += OnThemeChanged;
            if (!_themed && Visible) OnVisibleChanged(System.EventArgs.Empty);
        }

        protected override void OnHandleDestroyed(System.EventArgs e)
        {
            ThemeHelper.ThemeChanged -= OnThemeChanged;
            base.OnHandleDestroyed(e);
        }

        private void OnThemeChanged(object? sender, System.EventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(new System.Action(() =>
            {
                BackColor = GlassTokens.BackdropTop;
                ThemeHelper.Apply(this);
                Invalidate(true);
            }));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _backdrop?.Dispose(); _backdrop = null; }
            base.Dispose(disposing);
        }
    }
}
