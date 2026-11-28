using System;
using System.Globalization;

namespace YFaster.Core
{
    /// <summary>Định dạng lý trình kiểu "Km1+234.56" thường dùng trong hồ sơ giao thông Việt Nam.</summary>
    public static class StationFormatter
    {
        public static string Format(double station, int decimals = 2, string prefix = "Km")
        {
            if (decimals < 0 || decimals > 6) throw new ArgumentOutOfRangeException(nameof(decimals));
            if (double.IsNaN(station) || double.IsInfinity(station)) throw new ArgumentException("Lý trình không hợp lệ.", nameof(station));

            // Làm tròn TRƯỚC khi tách km để 999.999 -> Km1+000.00 thay vì Km0+1000.00
            double rounded = Math.Round(Math.Abs(station), decimals, MidpointRounding.AwayFromZero);
            long km = (long)Math.Floor(rounded / 1000.0);
            double meters = Math.Round(rounded - km * 1000.0, decimals, MidpointRounding.AwayFromZero);
            if (meters >= 1000.0) { km += 1; meters -= 1000.0; }

            string fmt = decimals == 0 ? "000" : "000." + new string('0', decimals);
            string sign = station < 0 && rounded > 0 ? "-" : string.Empty;
            return sign + prefix + km.ToString(CultureInfo.InvariantCulture) + "+" + meters.ToString(fmt, CultureInfo.InvariantCulture);
        }
    }
}
