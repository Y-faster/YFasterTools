using System.Windows;

namespace YFaster.UI.Windows
{
    public partial class AboutWindow : YFWindowBase
    {
        /// <param name="hostInfo">Mô tả môi trường đang chạy, ví dụ "AutoCAD R25.0 · Civil 3D: có".</param>
        public AboutWindow(string version, string hostInfo)
        {
            InitializeComponent();
            VersionText.Text = "Phiên bản " + version;
            HostText.Text = hostInfo;
        }

        private void OnClose(object sender, RoutedEventArgs e) => Close();
    }
}
