using System;
using System.Windows;

namespace YFaster.UI.Themes
{
    /// <summary>
    /// Nạp theme cho từng cửa sổ (không dùng Application.Resources vì plugin chạy trong tiến trình AutoCAD,
    /// không sở hữu đối tượng Application của WPF).
    /// </summary>
    public static class ThemeManager
    {
        /// <summary>Theme hiện tại. Phía AutoCAD gán theo biến hệ thống COLORTHEME (0 = tối, 1 = sáng).</summary>
        public static bool IsDark { get; set; } = true;

        private const string Base = "pack://application:,,,/YFaster.UI;component/Themes/";

        public static void Apply(FrameworkElement element)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            var md = element.Resources.MergedDictionaries;
            md.Clear();
            md.Add(new ResourceDictionary { Source = new Uri(Base + (IsDark ? "Colors.Dark.xaml" : "Colors.Light.xaml"), UriKind.Absolute) });
            md.Add(new ResourceDictionary { Source = new Uri(Base + "Controls.xaml", UriKind.Absolute) });
        }
    }
}
