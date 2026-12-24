using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace YFaster.UI.Design
{
    /// <summary>Các hàm vẽ dùng chung của giao diện Glass Liquid (GDI+).</summary>
    public static class GlassRenderer
    {
        /// <summary>Hình chữ nhật bo góc. Bán kính tự kẹp theo cạnh ngắn.</summary>
        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Max(0F, Math.Min(radius * 2F, Math.Min(r.Width, r.Height)));
            if (d < 1F)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Nền tầng 0 (đặc) cho cả vùng client của form/palette. Bản Graphite bỏ gradient và vầng sáng.</summary>
        public static void PaintBackdrop(Graphics g, Rectangle client)
        {
            if (client.Width <= 0 || client.Height <= 0) return;
            using (var br = new SolidBrush(GlassTokens.Layer0)) g.FillRectangle(br, client);
        }

        /// <summary>
        /// Như <see cref="PaintBackdrop(Graphics, Rectangle)"/>. Bản kính cũ đệm bitmap; nền đặc vẽ thẳng nhanh hơn,
        /// và đổi theme sáng/tối không phải dựng lại bitmap. Tham số cache giữ để mã gọi cũ không đổi.
        /// </summary>
        public static void PaintBackdrop(Graphics g, Rectangle client, ref Bitmap? cache)
        {
            if (cache != null) { cache.Dispose(); cache = null; }
            PaintBackdrop(g, client);
        }

        /// <summary>Vẽ một thẻ (tầng 1): nền đặc, viền 1 px, bo góc.</summary>
        public static void PaintGlass(Graphics g, Rectangle r, int radius, Color fill)
        {
            if (r.Width <= 2 || r.Height <= 2) return;
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rf = new RectangleF(r.X + 0.5F, r.Y + 0.5F, r.Width - 1F, r.Height - 1F);
            using (var path = RoundRect(rf, radius))
            {
                using (var br = new SolidBrush(fill)) g.FillPath(br, path);
                using (var pen = new Pen(GlassTokens.Layer1Border)) g.DrawPath(pen, path);
            }
            g.SmoothingMode = old;
        }

        /// <summary>Đổi px ở 96 DPI sang px thực theo DPI của bề mặt đang vẽ.</summary>
        public static int Scale(Graphics g, int px) => (int)Math.Round(px * g.DpiX / 96F);

        /// <summary>Font giao diện: Segoe UI Variable nếu có, không thì Segoe UI.</summary>
        public static Font CreateFont(float size, FontStyle style = FontStyle.Regular)
        {
            foreach (var name in GlassTokens.FontFamilies)
            {
                using (var probe = new Font(name, size, style, GraphicsUnit.Point))
                {
                    if (string.Equals(probe.Name, name, StringComparison.OrdinalIgnoreCase))
                        return new Font(name, size, style, GraphicsUnit.Point);
                }
            }
            return new Font(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Point);
        }

        /// <summary>Font tiêu đề Semibold (họ "Segoe UI Semibold"); máy không có thì Bold của font thường.</summary>
        public static Font CreateTitleFont(float size)
        {
            foreach (var name in GlassTokens.TitleFamilies)
            {
                using (var probe = new Font(name, size, FontStyle.Regular, GraphicsUnit.Point))
                {
                    if (string.Equals(probe.Name, name, StringComparison.OrdinalIgnoreCase))
                        return new Font(name, size, FontStyle.Regular, GraphicsUnit.Point);
                }
            }
            return CreateFont(size, FontStyle.Bold);
        }
    }
}
