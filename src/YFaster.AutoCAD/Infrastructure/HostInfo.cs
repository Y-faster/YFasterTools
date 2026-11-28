using System;
using System.Linq;
using YFaster.UI.Themes;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace YFaster.AutoCAD.Infrastructure
{
    /// <summary>Thông tin môi trường AutoCAD đang chạy.</summary>
    internal static class HostInfo
    {
        /// <summary>Ví dụ "R25.0" (AutoCAD 2025). Lấy từ ACADVER, bỏ phần hậu tố "s (LMS Tech)".</summary>
        public static string Series
        {
            get
            {
                try
                {
                    var v = Convert.ToString(AcApp.GetSystemVariable("ACADVER")) ?? string.Empty;
                    return "R" + new string(v.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray());
                }
                catch { return "R?"; }
            }
        }

        /// <summary>COLORTHEME: 0 = tối, 1 = sáng.</summary>
        public static bool IsDarkTheme
        {
            get
            {
                try { return Convert.ToInt32(AcApp.GetSystemVariable("COLORTHEME")) == 0; }
                catch { return true; }
            }
        }

        public static void ApplyThemeToUi() => ThemeManager.IsDark = IsDarkTheme;

        public static bool IsCivil3D =>
            AppDomain.CurrentDomain.GetAssemblies()
                .Any(a => string.Equals(a.GetName().Name, "AeccDbMgd", StringComparison.OrdinalIgnoreCase));
    }
}
