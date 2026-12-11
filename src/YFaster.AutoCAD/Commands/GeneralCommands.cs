using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Ribbon;
using YFaster.Core;
using YFaster.UI.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.AutoCAD.Commands.GeneralCommands))]

namespace YFaster.AutoCAD.Commands
{
    /// <summary>Lệnh hệ thống của plugin.</summary>
    public sealed class GeneralCommands
    {
        [CommandMethod("YT_ABOUT")]
        [RibbonCommand(Discipline.HeThong, "Giới thiệu", Glyph = "i", Order = 900, Large = false,
            Tooltip = "Thông tin phiên bản YFaster và môi trường đang chạy.")]
        public void About()
        {
            HostInfo.ApplyThemeToUi();
            var host = "Môi trường: AutoCAD " + HostInfo.Series + " · Civil 3D: " + (Civil3DLoader.IsLoaded ? "đã nạp" : "không");
            AcApp.ShowModalWindow(new AboutWindow(PluginApp.Version, host));
        }

        [CommandMethod("YT_RIBBON")]
        [RibbonCommand(Discipline.HeThong, "Nạp lại Ribbon", Glyph = "↻", Order = 910, Large = false,
            Tooltip = "Dựng lại tab YFaster (dùng khi tab bị mất sau khi đổi workspace).")]
        public void ReloadRibbon()
        {
            Civil3DLoader.TryLoad();
            RibbonBuilder.Rebuild();
            Log.Info("Đã dựng lại tab YFaster.");
        }
    }
}
