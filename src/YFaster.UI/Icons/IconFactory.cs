using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YFaster.UI.Icons
{
    /// <summary>
    /// Sinh icon Ribbon bằng code (ô vuông bo góc + ký tự) để khung chạy được ngay khi chưa có bộ icon thiết kế.
    /// Khi có icon thật, đặt PNG/SVG vào Resources và thay thế tại RibbonBuilder.
    /// </summary>
    public static class IconFactory
    {
        public static ImageSource Create(string glyph, string colorHex, int size)
        {
            var color = (Color)ColorConverter.ConvertFromString(colorHex);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                double r = size * 0.22;
                dc.DrawRoundedRectangle(new SolidColorBrush(color), null, new Rect(0.5, 0.5, size - 1, size - 1), r, r);
                var text = new FormattedText(
                    string.IsNullOrEmpty(glyph) ? "Y" : glyph,
                    CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    size * (glyph != null && glyph.Length > 1 ? 0.42 : 0.56), Brushes.White, 1.0);
                dc.DrawText(text, new Point((size - text.Width) / 2, (size - text.Height) / 2));
            }
            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            return bmp;
        }
    }
}
