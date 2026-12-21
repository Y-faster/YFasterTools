using System;
using System.Globalization;

namespace YFaster.Core.GiaoThong
{
    /// <summary>Đọc lý trình người dùng nhập.</summary>
    public static class StationParser
    {
        /// <summary>
        /// Nhận số mét ("1250.5", "1250,5") hoặc dạng Km ("Km1+250.50", "1+250,5", "-Km0+100"). Khoảng trắng bị bỏ.
        /// Phần mét sau dấu + phải trong [0, 1000).
        /// </summary>
        public static bool TryParse(string? text, out double station)
        {
            station = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text!.Trim().Replace(" ", string.Empty);
            bool neg = s.StartsWith("-", StringComparison.Ordinal);
            if (neg) s = s.Substring(1);
            if (s.StartsWith("Km", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            int plus = s.IndexOf('+');
            if (plus >= 0)
            {
                if (!long.TryParse(s.Substring(0, plus), NumberStyles.None, CultureInfo.InvariantCulture, out long km)) return false;
                if (!TryNumber(s.Substring(plus + 1), out double m) || m < 0 || m >= 1000) return false;
                station = (km * 1000.0) + m;
            }
            else if (!TryNumber(s, out station) || station < 0)
            {
                return false;
            }
            if (neg) station = -station;
            return true;
        }

        private static bool TryNumber(string s, out double v)
        {
            v = 0;
            if (s.Length == 0 || s.IndexOf('-') >= 0 || s.IndexOf('+') >= 0) return false;
            // Một dấu phẩy, không có dấu chấm → phẩy thập phân
            if (s.IndexOf('.') < 0) s = s.Replace(',', '.');
            return double.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v);
        }
    }
}
