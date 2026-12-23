using System;

namespace YFaster.Core
{
    /// <summary>
    /// Màu RGB của chỉ số màu AutoCAD (ACI 1–255) theo bảng màu chuẩn trên nền tối, dùng cho ô màu xem trước trên giao diện.
    /// 1–9 cố định; 10–249 = 24 sắc độ (mỗi 15°) × 5 độ sáng (100/80/60/50/30%) × đậm (chẵn) hoặc nhạt nửa (lẻ); 250–255 = 6 mức xám.
    /// </summary>
    public static class AciPalette
    {
        private static readonly byte[] Gray = { 51, 91, 132, 173, 214, 255 };
        private static readonly double[] Value = { 1.0, 0.8, 0.6, 0.5, 0.3 };

        /// <summary>(R, G, B) của chỉ số màu; ngoài 1–255 → (128, 128, 128).</summary>
        public static (byte R, byte G, byte B) Rgb(int index)
        {
            switch (index)
            {
                case 1: return (255, 0, 0);
                case 2: return (255, 255, 0);
                case 3: return (0, 255, 0);
                case 4: return (0, 255, 255);
                case 5: return (0, 0, 255);
                case 6: return (255, 0, 255);
                case 7: return (255, 255, 255);
                case 8: return (128, 128, 128);
                case 9: return (192, 192, 192);
            }
            if (index >= 250 && index <= 255) { byte g = Gray[index - 250]; return (g, g, g); }
            if (index < 10 || index > 249) return (128, 128, 128);

            double hue = (index / 10 - 1) * 15.0;            // 10 → 0° (đỏ), 20 → 15°, …, 240 → 345°
            int shade = index % 10;
            double v = Value[shade / 2] * 255.0;
            double min = shade % 2 == 0 ? 0 : v * 0.5;          // lẻ: nhạt (bão hòa 50%)
            double h = hue / 60.0;
            int sector = (int)Math.Floor(h) % 6;
            double f = h - Math.Floor(h);
            double rise = min + (v - min) * f, fall = min + (v - min) * (1 - f);
            double r, gg, b;
            switch (sector)
            {
                case 0: r = v; gg = rise; b = min; break;
                case 1: r = fall; gg = v; b = min; break;
                case 2: r = min; gg = v; b = rise; break;
                case 3: r = min; gg = fall; b = v; break;
                case 4: r = rise; gg = min; b = v; break;
                default: r = v; gg = min; b = fall; break;
            }
            return (B(r), B(gg), B(b));
        }

        private static byte B(double x) => (byte)Math.Max(0, Math.Min(255, Math.Floor(x + 1e-9)));
    }
}
