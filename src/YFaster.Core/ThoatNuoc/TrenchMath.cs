using System;
using System.Collections.Generic;

namespace YFaster.Core.ThoatNuoc
{
    /// <summary>Khối lượng đào hào hình thang dọc ống, dùng chung cho Thoát nước và Cấp nước.</summary>
    public static class TrenchMath
    {
        /// <summary>
        /// Tích phân A(H) = B·H + m·H² theo các mặt cắt đã sắp theo khoảng cách. H âm (đáy hào cao hơn đất) tính bằng 0 và bật
        /// <paramref name="negative"/>. Trả null khi có ít hơn 2 mặt cắt hoặc thiếu cao độ đất ở bất kỳ mặt cắt nào.
        /// </summary>
        /// <param name="bottomAt">Cao độ đáy hào tại khoảng cách dọc ống.</param>
        public static double? CutVolume(IReadOnlyList<TnGroundSample> ground, Func<double, double> bottomAt, double bottomWidth, double sideSlope, out bool negative)
        {
            if (ground == null) throw new ArgumentNullException(nameof(ground));
            if (bottomAt == null) throw new ArgumentNullException(nameof(bottomAt));
            negative = false;
            if (ground.Count < 2) return null;
            foreach (var g in ground)
                if (!g.Z.HasValue) return null;

            double vol = 0, prevS = 0, prevA = 0;
            for (int i = 0; i < ground.Count; i++)
            {
                double s = ground[i].Distance;
                double h = ground[i].Z!.Value - bottomAt(s);
                if (h < 0) { negative = true; h = 0; }
                double a = (bottomWidth * h) + (sideSlope * h * h);
                if (i > 0) vol += (s - prevS) * (a + prevA) / 2;
                prevS = s;
                prevA = a;
            }
            return vol;
        }
    }
}
