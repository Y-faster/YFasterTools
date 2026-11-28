using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Ribbon;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: ExtensionApplication(typeof(YFaster.AutoCAD.PluginApp))]

namespace YFaster.AutoCAD
{
    /// <summary>
    /// Điểm vào của plugin. AutoCAD gọi Initialize() khi nạp DLL (qua bundle autoloader hoặc NETLOAD).
    /// Nguyên tắc: không làm việc nặng ở đây; dựng Ribbon khi Ribbon sẵn sàng, nạp Civil 3D khi rảnh (Idle).
    /// </summary>
    public sealed class PluginApp : IExtensionApplication
    {
        public void Initialize()
        {
            try
            {
                AssemblyResolver.Register();
                Log.Info("Đang khởi động YFaster " + Version + " (" + HostInfo.Series + ")...");
                AcApp.Idle += OnFirstIdle;
                AcApp.SystemVariableChanged += OnSystemVariableChanged;
            }
            catch (System.Exception ex)
            {
                Log.Error("Khởi động thất bại", ex);
            }
        }

        public void Terminate()
        {
            // AutoCAD đang thoát: không truy cập UI/Document ở đây.
        }

        public static string Version =>
            typeof(PluginApp).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

        private static void OnFirstIdle(object? sender, EventArgs e)
        {
            AcApp.Idle -= OnFirstIdle;
            try
            {
                HostInfo.ApplyThemeToUi();
                Civil3DLoader.TryLoad();
                RibbonBuilder.EnsureRibbon();
                Log.Info("YFaster sẵn sàng. Gõ YF_ABOUT để xem thông tin.");
            }
            catch (System.Exception ex)
            {
                Log.Error("Lỗi khi dựng giao diện", ex);
            }
        }

        private static void OnSystemVariableChanged(object? sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e)
        {
            // Đổi workspace có thể xóa tab tùy biến -> dựng lại; đổi theme -> cập nhật màu cửa sổ.
            if (string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase))
                RibbonBuilder.Rebuild();
            else if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase))
                HostInfo.ApplyThemeToUi();
        }
    }
}
