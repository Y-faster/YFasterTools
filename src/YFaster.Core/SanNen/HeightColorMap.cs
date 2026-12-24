using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace YFaster.Core.SanNen
{
    [Description("Tham số YT_SN_TOMAU: tô màu ô theo chiều cao đào đắp trung bình (khối lượng ròng / diện tích ô) để soát nhanh.")]
    public sealed class ColorMapInput
    {
        [Description("Tên lô. Rỗng = mọi lô.")] public List<string> LotNames { get; set; } = new List<string>();
        [Description("Bước phân cấp (m). Bỏ trống = tự chọn bước tròn để có Classes cấp mỗi phía.")] public double? Step { get; set; }
        [Description("Số cấp mỗi phía (đào, đắp), 1..5. Mặc định 5.")] public int Classes { get; set; } = 5;
        [Description("Độ trong suốt hatch (0..90 %). Mặc định 50.")] public int Transparency { get; set; } = 50;
        [Description("Vẽ chú giải cạnh khu.")] public bool Legend { get; set; } = true;
    }

    [Description("Kết quả YT_SN_TOMAU.")]
    public sealed class ColorMapResult
    {
        [Description("Số hatch đã vẽ.")] public int Hatches { get; set; }
        [Description("Bước phân cấp đã dùng (m).")] public double Step { get; set; }
        [Description("Các cấp: nhãn và chỉ số màu.")] public List<ColorClass> Classes { get; set; } = new List<ColorClass>();
        public List<string> Notes { get; set; } = new List<string>();
    }

    [Description("Một cấp màu.")]
    public sealed class ColorClass
    {
        [Description("Chỉ số cấp: âm = đào, dương = đắp.")] public int Index { get; set; }
        [Description("Nhãn, ví dụ \"Đắp 0.50–1.00\".")] public string Label { get; set; } = string.Empty;
        [Description("Chỉ số màu AutoCAD.")] public int Color { get; set; }
        [Description("Số ô thuộc cấp.")] public int Count { get; set; }
    }

    /// <summary>Phân cấp chiều cao đào đắp và bảng màu: đào sắc đỏ, đắp sắc xanh dương, đậm dần theo độ sâu.</summary>
    public static class HeightColorMap
    {
        // Nhạt → đậm (ACI): đỏ 11,10,12,14,16; xanh dương 151,150,152,154,156 (sắc 210°)
        private static readonly int[] CutColors = { 11, 10, 12, 14, 16 };
        private static readonly int[] FillColors = { 151, 150, 152, 154, 156 };

        /// <summary>Bước tròn (1, 2, 2.5, 5 × 10^k) sao cho maxAbs / bước ≤ classes.</summary>
        public static double AutoStep(double maxAbs, int classes)
        {
            classes = Math.Max(1, Math.Min(5, classes));
            if (!(maxAbs > 0)) return 0.5;
            double raw = maxAbs / classes;
            double p = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            foreach (double m in new[] { 1, 2, 2.5, 5, 10 })
                if (m * p >= raw - 1e-12) return m * p;
            return 10 * p;
        }

        /// <summary>Cấp của chiều cao h: đắp 1..n (h > 0), đào −1..−n (h ≤ 0, ô không đào không đắp xếp vào cấp đào nhạt nhất); vượt cấp cuối dồn vào cấp cuối.</summary>
        public static int Classify(double h, double step, int classes)
        {
            classes = Math.Max(1, Math.Min(5, classes));
            int k = (int)Math.Floor(Math.Abs(h) / step) + 1;
            k = Math.Min(k, classes);
            return h <= 0 ? -k : k;
        }

        public static int ColorOf(int index, int classes)
        {
            classes = Math.Max(1, Math.Min(5, classes));
            int k = Math.Abs(index) - 1;
            // Ít cấp thì lấy màu trải đều từ nhạt tới đậm
            int pos = classes == 1 ? 2 : (int)Math.Round(k * 4.0 / (classes - 1));
            return index < 0 ? CutColors[pos] : FillColors[pos];
        }

        public static string LabelOf(int index, double step, int classes)
        {
            int k = Math.Abs(index);
            string a = ((k - 1) * step).ToString("0.##", CultureInfo.InvariantCulture);
            string b = (k * step).ToString("0.##", CultureInfo.InvariantCulture);
            string side = index < 0 ? "Đào " : "Đắp ";
            return k >= Math.Max(1, Math.Min(5, classes)) ? side + "≥ " + a + " m" : side + a + "–" + b + " m";
        }

        /// <summary>Danh sách cấp từ đào sâu nhất tới đắp cao nhất.</summary>
        public static List<ColorClass> Legend(double step, int classes)
        {
            classes = Math.Max(1, Math.Min(5, classes));
            var res = new List<ColorClass>();
            for (int k = classes; k >= 1; k--) res.Add(new ColorClass { Index = -k, Label = LabelOf(-k, step, classes), Color = ColorOf(-k, classes) });
            for (int k = 1; k <= classes; k++) res.Add(new ColorClass { Index = k, Label = LabelOf(k, step, classes), Color = ColorOf(k, classes) });
            return res;
        }

        /// <summary>Chiều cao TB của ô = khối lượng ròng / diện tích; ô thiếu cao độ → null.</summary>
        public static double? CellHeight(GridCell c)
            => c.Status == CellStatus.ThieuCaoDo || !(c.Area > 0) ? (double?)null : c.Net / c.Area;
    }
}
