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
                Log.Info("YFaster sẵn sàng. Gõ YT_ABOUT để xem thông tin.");
            }
            catch (System.Exception ex)
            {
                Log.Error("Lỗi khi dựng giao diện", ex);
            }
        }

        // Đã gắn handler Idle chờ dựng lại Ribbon hay chưa (sự kiện chỉ bắn trên luồng UI nên không cần khóa).
        private static bool _rebuildPending;

        /// <summary>Gắn handler Idle một lần; WSCURRENT đổi nhiều lần liên tiếp cũng chỉ dựng lại một lần.</summary>
        private static void ScheduleRibbonRebuild()
        {
            if (_rebuildPending) return;
            _rebuildPending = true;
            AcApp.Idle += OnIdleRebuildRibbon;
        }

        private static void OnIdleRebuildRibbon(object? sender, EventArgs e)
        {
            // Tự gỡ trước khi làm việc để không chạy lại ở các lần Idle sau.
            AcApp.Idle -= OnIdleRebuildRibbon;
            _rebuildPending = false;
            try
            {
                RibbonBuilder.Rebuild();
            }
            catch (System.Exception ex)
            {
                Log.Error("Lỗi khi dựng lại Ribbon sau khi đổi workspace", ex);
            }
        }

        private static void OnSystemVariableChanged(object? sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e)
        {
            // Đổi workspace có thể xóa tab tùy biến -> dựng lại; đổi theme -> cập nhật màu cửa sổ.
            // Không dựng lại ngay trong sự kiện (AutoCAD còn đang nạp workspace/CUI): hẹn đến lần Idle kế tiếp.
            if (string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase))
                ScheduleRibbonRebuild();
            else if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase))
                HostInfo.ApplyThemeToUi();
        }
    }
}
