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

        /// <summary>Vẽ nền phía sau kính cho cả vùng client của form/palette.</summary>
        public static void PaintBackdrop(Graphics g, Rectangle client)
        {
            if (client.Width <= 0 || client.Height <= 0) return;
            using (var br = new LinearGradientBrush(client, GlassTokens.BackdropTop, GlassTokens.BackdropBottom, LinearGradientMode.Vertical))
                g.FillRectangle(br, client);

            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int s = Math.Max(client.Width, client.Height);
            PaintGlow(g, new Rectangle(client.Right - s * 3 / 4, client.Top - s / 2, s, s), GlassTokens.GlowA);
            PaintGlow(g, new Rectangle(client.Left - s / 2, client.Bottom - s / 2, s, s), GlassTokens.GlowB);
            g.SmoothingMode = old;
        }

        /// <summary>
        /// Vẽ backdrop từ bitmap đệm theo kích thước client (review 24/12, K1a): mỗi control con trong suốt
        /// đều gọi lại nền của cha, vẽ gradient + vầng sáng mỗi lần rất tốn; bitmap chỉ dựng lại khi đổi cỡ.
        /// </summary>
        public static void PaintBackdrop(Graphics g, Rectangle client, ref Bitmap? cache)
        {
            if (client.Width <= 0 || client.Height <= 0) return;
            if (cache == null || cache.Width != client.Width || cache.Height != client.Height)
            {
                cache?.Dispose();
                cache = new Bitmap(client.Width, client.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var bg = Graphics.FromImage(cache))
                    PaintBackdrop(bg, new Rectangle(0, 0, client.Width, client.Height));
            }
            g.DrawImageUnscaled(cache, client.Location);
        }

        private static void PaintGlow(Graphics g, Rectangle r, Color c)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(r);
                using (var br = new PathGradientBrush(path))
                {
                    br.CenterColor = c;
                    br.SurroundColors = new[] { Color.FromArgb(0, c) };
                    g.FillPath(br, path);
                }
            }
        }

        /// <summary>Vẽ một khối kính: nền bán trong suốt, viền mảnh và vệt sáng mép trên.</summary>
        public static void PaintGlass(Graphics g, Rectangle r, int radius, Color fill)
        {
            if (r.Width <= 2 || r.Height <= 2) return;
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rf = new RectangleF(r.X + 0.5F, r.Y + 0.5F, r.Width - 1F, r.Height - 1F);
            using (var path = RoundRect(rf, radius))
            {
                using (var br = new SolidBrush(fill)) g.FillPath(br, path);

                // Vệt sáng: dải sáng mờ dần trong 40% chiều cao phía trên.
                var top = new RectangleF(rf.X, rf.Y, rf.Width, Math.Max(2F, rf.Height * 0.4F));
                using (var hl = new LinearGradientBrush(top, Color.FromArgb(22, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical))
                {
                    var clip = g.Clip;
                    g.SetClip(path, CombineMode.Intersect);
                    g.FillRectangle(hl, top);
                    g.Clip = clip;
                }
                using (var pen = new Pen(GlassTokens.GlassBorder)) g.DrawPath(pen, path);
            }
            using (var pen = new Pen(GlassTokens.GlassHighlight))
                g.DrawLine(pen, rf.X + radius, rf.Y + 1F, rf.Right - radius, rf.Y + 1F);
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
    }
}
