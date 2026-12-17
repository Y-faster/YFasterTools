using System;
using System.IO;
using System.Text;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Ribbon;
using YFaster.Core;
using YFaster.Core.Services;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.AutoCAD.Commands.GeneralCommands))]

namespace YFaster.AutoCAD.Commands
{
    /// <summary>Lệnh hệ thống của plugin (panel Hệ thống, tab YT CAD).</summary>
    public sealed class GeneralCommands
    {
        [CommandMethod("YT_ABOUT")]
        [RibbonCommand(Discipline.HeThong, "Giới thiệu", Glyph = "i", Order = 900, Large = false,
            Tooltip = "Thông tin phiên bản YFaster và môi trường đang chạy.",
            Description = "Mở hộp thoại giới thiệu: phiên bản YFaster, phiên bản AutoCAD (ACADVER), Civil 3D đã nạp hay chưa, giấy phép và liên kết GitHub. Không đọc hay sửa bản vẽ.",
            Access = CommandAccess.ReadOnly)]
        public void About()
        {
            HostInfo.ApplyThemeToUi();
            var host = "AutoCAD " + HostInfo.Series + " · Civil 3D: " + (Civil3DLoader.IsLoaded ? "đã nạp" : "không");
            using (var form = new AboutForm(PluginApp.Version, host))
                AcApp.ShowModalDialog(form);
        }

        [CommandMethod("YT_RIBBON")]
        [RibbonCommand(Discipline.HeThong, "Nạp lại Ribbon", Glyph = "↻", Order = 910, Large = false,
            Tooltip = "Dựng lại tab YT Civil 3D / YT CAD (dùng khi tab bị mất sau khi đổi workspace).",
            Description = "Thử nạp nhóm lệnh Civil 3D (nếu đang chạy Civil 3D) rồi xóa và dựng lại các tab YT Civil 3D, YT CAD từ danh mục lệnh. Không đọc hay sửa bản vẽ.",
            Access = CommandAccess.ReadOnly)]
        public void ReloadRibbon()
        {
            Civil3DLoader.TryLoad();
            RibbonBuilder.Rebuild();
            Log.Info("Đã dựng lại tab YFaster.");
        }

        [CommandMethod("YT_GIAODIEN")]
        [RibbonCommand(Discipline.HeThong, "Mẫu giao diện", Glyph = "◈", Order = 930, Large = false,
            Tooltip = "Xem mẫu giao diện Glass Liquid dùng chung (không khóa màn hình).",
            Description = "Mở form mẫu giao diện Glass Liquid không modal: palette tuyến, hộp nhập kiểu Rải cọc, nút thử xuất Excel có thanh tiến trình và thông báo hỏi mở tệp (ghi tệp mẫu vào thư mục TEMP). Không đọc hay sửa bản vẽ.",
            Access = CommandAccess.ReadOnly)]
        public void MauGiaoDien()
        {
            UiHost.ShowModeless(() => new GlassGalleryForm());
        }

        [CommandMethod("YT_DANHMUC")]
        [RibbonCommand(Discipline.HeThong, "Danh mục lệnh", Glyph = "≡", Order = 920, Large = false,
            Tooltip = "Xuất danh mục lệnh YFaster ra file JSON cho AI agent.",
            Description = "Xuất danh mục mọi lệnh YFaster đang nạp (tên, mô tả, tab/panel, mức truy cập, có dịch vụ headless hay không, JSON schema đầu vào/kết quả) ra %LOCALAPPDATA%\\YFaster\\catalog.json (UTF-8). In đường dẫn và số lệnh ra dòng lệnh. Không đọc hay sửa bản vẽ.",
            Access = CommandAccess.ReadOnly)]
        public void DanhMucLenh()
        {
            try
            {
                var json = CommandCatalog.ExportJson();
                int count = CommandCatalog.Discover().Count;
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YFaster");
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, "catalog.json");
                File.WriteAllText(path, json, new UTF8Encoding(false));
                Log.Info("Đã xuất danh mục " + count + " lệnh: " + path);
            }
            catch (System.Exception ex)
            {
                Log.Error("Không xuất được danh mục lệnh", ex);
            }
        }
    }
}
