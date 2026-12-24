using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace YFaster.Core.Cad
{
    /// <summary>Hình chữ nhật trục song song (khung bao khung tên trong Model).</summary>
    public readonly struct Box2
    {
        public Box2(double minX, double minY, double maxX, double maxY)
        {
            MinX = Math.Min(minX, maxX);
            MinY = Math.Min(minY, maxY);
            MaxX = Math.Max(minX, maxX);
            MaxY = Math.Max(minY, maxY);
        }

        public double MinX { get; }
        public double MinY { get; }
        public double MaxX { get; }
        public double MaxY { get; }
        public double Width => MaxX - MinX;
        public double Height => MaxY - MinY;
        public double CenterX => (MinX + MaxX) / 2;
        public double CenterY => (MinY + MaxY) / 2;
    }

    /// <summary>Cách sắp các khung tên trong Model.</summary>
    public enum SheetOrder
    {
        [Description("Theo hàng: trên xuống dưới, trong hàng trái sang phải")]
        Rows = 0,
        [Description("Theo cột: trái sang phải, trong cột trên xuống dưới")]
        Columns = 1,
    }

    /// <summary>Sắp khung tên trong Model theo hàng/cột, có dung sai để khung lệch nhau ít vẫn cùng hàng.</summary>
    public static class SheetSorter
    {
        /// <summary>
        /// Trả chỉ số các khung theo thứ tự in. Dung sai hàng (cột) = 1/2 chiều cao (rộng) của khung nhỏ nhất:
        /// hai khung có tâm lệch nhau ít hơn dung sai được xem là cùng hàng (cột).
        /// </summary>
        public static List<int> Sort(IReadOnlyList<Box2> boxes, SheetOrder order = SheetOrder.Rows)
        {
            if (boxes == null) throw new ArgumentNullException(nameof(boxes));
            var idx = Enumerable.Range(0, boxes.Count).ToList();
            if (boxes.Count < 2) return idx;

            bool rows = order == SheetOrder.Rows;
            double tol = 0.5 * boxes.Min(b => rows ? b.Height : b.Width);
            if (tol <= 0) tol = 1e-9;

            // Trục chính: hàng → tâm Y giảm dần; cột → tâm X tăng dần.
            Func<int, double> primary = rows ? (Func<int, double>)(i => -boxes[i].CenterY) : i => boxes[i].CenterX;
            Func<int, double> secondary = rows ? (Func<int, double>)(i => boxes[i].CenterX) : i => -boxes[i].CenterY;

            var sorted = idx.OrderBy(primary).ToList();
            var result = new List<int>(boxes.Count);
            int start = 0;
            while (start < sorted.Count)
            {
                double anchor = primary(sorted[start]);
                int end = start + 1;
                while (end < sorted.Count && primary(sorted[end]) - anchor < tol) end++;
                result.AddRange(sorted.GetRange(start, end - start).OrderBy(secondary));
                start = end;
            }
            return result;
        }
    }
}
