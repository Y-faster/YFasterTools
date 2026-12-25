using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.Core;
using YFaster.Core.Cad;
using YFaster.Core.Services;
using YFaster.UI.Cad;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.AutoCAD.CadTools.CadSettingsCommands))]

namespace YFaster.AutoCAD.CadTools
{
    /// <summary>YT_CAIDAT: cài đặt chung khối CAD.</summary>
    public sealed class CadSettingsCommands
    {
        [CommandMethod("YT_CAIDAT")]
        [RibbonCommand(Discipline.HeThong, "Cài đặt", Glyph = "⚙", Order = 800, Large = false,
            Tooltip = "Cài đặt chung khối CAD: máy in PDF, nét in, khổ giấy, mẫu tên tệp, tên block khung tên.",
            Description = "Mở hộp thoại cài đặt khối CAD, lưu ở %LOCALAPPDATA%\\YFaster\\cad.settings.json: máy in PDF (.pc3), bảng nét in, "
                + "khổ mặc định, thư mục xuất, mẫu tên tệp, gộp 1 tệp, tên block khung tên, mẫu số tờ. Không đọc hay sửa bản vẽ.",
            Access = CommandAccess.ReadOnly)]
        public void CaiDat()
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            var settings = CadSettings.Load(CadSettings.DefaultPath, out var error);
            if (error != null) ed?.WriteMessage("\n[YFaster] " + error);

            // Không modal: bấm Lưu thì ghi tệp cài đặt ngay lúc form đóng (không đụng bản vẽ).
            UiHost.ShowModeless(() => new CadSettingsForm(settings, CadSettings.DefaultPath), form =>
            {
                try
                {
                    form.Settings.SaveKeepingTemplates(CadSettings.DefaultPath);
                    AcApp.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[YFaster] Đã lưu cài đặt: " + CadSettings.DefaultPath);
                }
                catch (System.Exception ex)
                {
                    Log.Error("Không lưu được cài đặt", ex);
                }
                return null;
            });
        }
    }
}
