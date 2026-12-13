using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace YFaster.UI.Icons
{
    /// <summary>
    /// Sinh icon bằng code (ô vuông bo góc màu chuyên ngành + ký tự trắng) để khung chạy được ngay khi chưa có bộ icon thiết kế.
    /// Khi có icon thật, đặt PNG vào Resources và thay thế tại nơi dựng Ribbon.
    /// </summary>
    public static class IconFactory
    {
        /// <summary>Tạo icon vuông <paramref name="size"/>×<paramref name="size"/> px, 32bpp ARGB, nền trong suốt ngoài ô bo góc.</summary>
        /// <param name="glyph">Ký tự hiển thị (1–3 ký tự). Rỗng thì dùng "Y".</param>
        /// <param name="colorHex">Màu nền dạng "#RRGGBB" hoặc "#AARRGGBB". Sai định dạng thì dùng màu nhấn.</param>
        /// <param name="size">Cạnh icon (px), tối thiểu 8.</param>
        /// <remarks>Bên gọi chịu trách nhiệm Dispose bitmap.</remarks>
        public static Bitmap Create(string glyph, string colorHex, int size)
        {
            size = Math.Max(8, size);
            string text = string.IsNullOrEmpty(glyph) ? "Y" : glyph;
            var back = ParseColor(colorHex);

            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            try
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                    float radius = size * 0.22f;
                    var rect = new RectangleF(0.5f, 0.5f, size - 1f, size - 1f);
                    using (var path = RoundedRect(rect, radius))
                    using (var brush = new SolidBrush(back))
                    {
                        g.FillPath(brush, path);
                    }

                    // Cỡ chữ theo pixel: 1 ký tự to hơn, nhiều ký tự nhỏ lại cho vừa ô.
                    float em = size * (text.Length > 2 ? 0.34f : text.Length > 1 ? 0.42f : 0.56f);
                    using (var font = new Font("Segoe UI", em, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var fore = new SolidBrush(Color.White))
                    using (var fmt = new StringFormat(StringFormat.GenericTypographic))
                    {
                        fmt.Alignment = StringAlignment.Center;
                        fmt.LineAlignment = StringAlignment.Center;
                        fmt.FormatFlags |= StringFormatFlags.NoWrap;
                        g.DrawString(text, font, fore, new RectangleF(0, 0, size, size), fmt);
                    }
                }
                return bmp;
            }
            catch
            {
                bmp.Dispose();
                throw;
            }
        }

        /// <summary>Đường bao hình chữ nhật bo 4 góc.</summary>
        private static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Đọc "#RRGGBB"/"#AARRGGBB" (có hoặc không có dấu #); sai thì trả màu nhấn.</summary>
        private static Color ParseColor(string colorHex)
        {
            string s = (colorHex ?? string.Empty).Trim().TrimStart('#');
            if ((s.Length == 6 || s.Length == 8)
                && uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v))
            {
                if (s.Length == 6) v |= 0xFF000000u;
                return Color.FromArgb(unchecked((int)v));
            }
            return ThemeHelper.Accent;
        }
    }
}
