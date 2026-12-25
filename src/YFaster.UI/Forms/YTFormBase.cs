using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Form gốc của plugin: font Segoe UI 9pt, co giãn theo DPI, Esc để đóng, áp theme khi nạp,
    /// nhớ vị trí/kích thước theo tên lớp trong phiên làm việc. Mọi form của YFaster kế thừa lớp này.
    /// Quy ước (Yan 2026-12-17): mở form bằng Application.ShowModelessDialog (không khóa màn hình AutoCAD),
    /// mọi thao tác sửa bản vẽ từ form phải khóa tài liệu (DocumentLock); xuất tệp dùng <see cref="ExportRunner"/>.
    /// </summary>
    public class YTFormBase : Form
    {
        // Vị trí/kích thước form theo tên lớp, chỉ sống trong phiên AutoCAD hiện tại (không ghi ra đĩa).
        private static readonly Dictionary<string, Rectangle> SavedBounds = new Dictionary<string, Rectangle>();

        // Phần tối thiểu của form phải nằm trong màn hình thì mới khôi phục vị trí cũ.
        private const int MinVisible = 80;

        // Font dùng chung cho mọi form (không tạo Font/GDI handle mới mỗi lần mở form).
        // Sống suốt phiên AutoCAD; KHÔNG Dispose (Form.Dispose cũng không dispose Font được gán).
        private static readonly Font SharedFont = Design.GlassRenderer.CreateFont(Design.GlassTokens.FontSize);

        public YTFormBase()
        {
            Font = SharedFont;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        /// <summary>Khóa lưu vị trí: tên đầy đủ của lớp form cụ thể.</summary>
        private string BoundsKey => GetType().FullName ?? GetType().Name;

        /// <summary>Đang mở trong Visual Studio Designer (không áp theme, không khôi phục vị trí).</summary>
        private bool InDesigner => DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!InDesigner)
            {
                _dwmBorder = ThemeHelper.ApplyTitleBar(this);
                ThemeHelper.ThemeChanged += OnThemeChanged;
            }
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            ThemeHelper.ThemeChanged -= OnThemeChanged;
            base.OnHandleDestroyed(e);
        }

        /// <summary>COLORTHEME đổi khi form đang mở: áp lại màu và thanh tiêu đề.</summary>
        private void OnThemeChanged(object? sender, EventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(new Action(() =>
            {
                ThemeHelper.Apply(this);
                _dwmBorder = ThemeHelper.ApplyTitleBar(this);
                Invalidate(true);
            }));
        }

        private Bitmap? _backdrop;
        // Windows 10 không nhận màu viền DWM: form #111316 cạnh vùng vẽ chỉ 1,18:1, nên tự vẽ viền 1 px.
        private bool _dwmBorder = true;

        /// <summary>Kiểu Glass: vẽ nền phía sau kính (gradient + vầng sáng); control con trong suốt sẽ thấy nền này.</summary>
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (!InDesigner && ThemeHelper.Style == UiStyle.Glass)
            {
                Design.GlassRenderer.PaintBackdrop(e.Graphics, ClientRectangle, ref _backdrop);
                if (!_dwmBorder && FormBorderStyle != FormBorderStyle.None)
                    using (var pen = new Pen(Design.GlassTokens.WindowBorder))
                        e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
            else
                base.OnPaintBackground(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _backdrop?.Dispose(); _backdrop = null; }
            base.Dispose(disposing);
        }

        protected override void OnLoad(EventArgs e)
        {
            if (!InDesigner) ThemeHelper.Apply(this);

            // base.OnLoad thực hiện co giãn DPI và căn giữa form modal, nên khôi phục vị trí SAU đó để ghi đè.
            base.OnLoad(e);

            if (!InDesigner) RestoreSavedBounds();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel || InDesigner) return;
            var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            if (r.Width > 0 && r.Height > 0) SavedBounds[BoundsKey] = r;
        }

        /// <summary>Esc đóng form (xử lý ở đây để control con như DataGridView không nuốt mất phím).</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Đã khôi phục bề rộng, chiều cao của lần mở trước (đã phóng theo cỡ chữ, không phóng thêm).</summary>
        protected bool SizeRestored { get; private set; }

        private void RestoreSavedBounds()
        {
            if (!SavedBounds.TryGetValue(BoundsKey, out var r)) return;
            if (!IsOnScreen(r)) return;

            bool resizable = FormBorderStyle == FormBorderStyle.Sizable
                          || FormBorderStyle == FormBorderStyle.SizableToolWindow;
            if (resizable)
            {
                // Không nhỏ hơn MinimumSize (Bounds tự kẹp nhưng làm rõ ý đồ).
                int w = Math.Max(r.Width, MinimumSize.Width);
                int h = Math.Max(r.Height, MinimumSize.Height);
                Bounds = new Rectangle(r.X, r.Y, w, h);
                SizeRestored = true;
            }
            else
            {
                // Form cố định kích thước: chỉ khôi phục vị trí.
                Location = r.Location;
            }
        }

        /// <summary>Kiểm tra thanh tiêu đề còn nằm đủ trong vùng làm việc của một màn hình đang cắm.</summary>
        private static bool IsOnScreen(Rectangle r)
        {
            // Lấy dải trên cùng của form (thanh tiêu đề) để chắc chắn người dùng còn kéo được form.
            var titleBar = new Rectangle(r.X, r.Y, r.Width, Math.Min(r.Height, 30));
            foreach (var screen in Screen.AllScreens)
            {
                var inter = Rectangle.Intersect(screen.WorkingArea, titleBar);
                if (inter.Width >= Math.Min(MinVisible, r.Width) && inter.Height > 0) return true;
            }
            return false;
        }
    }
}
