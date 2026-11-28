using System.Windows;
using YFaster.UI.Themes;

namespace YFaster.UI.Windows
{
    /// <summary>Cửa sổ gốc: tự nạp theme và style chung. Mọi cửa sổ của plugin kế thừa lớp này.</summary>
    public class YFWindowBase : Window
    {
        public YFWindowBase()
        {
            ThemeManager.Apply(this);
            SetResourceReference(StyleProperty, "YF.Window");
        }
    }
}
