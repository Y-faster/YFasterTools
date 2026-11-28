using System;
using System.Windows.Input;
using Autodesk.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace YFaster.AutoCAD.Ribbon
{
    /// <summary>
    /// Gửi macro của nút vào dòng lệnh. Dùng SendStringToExecute (không gọi trực tiếp phương thức)
    /// để lệnh chạy đúng ngữ cảnh document, có Undo, lặp lại bằng Enter và hủy bằng Esc như lệnh gốc.
    /// </summary>
    internal sealed class RibbonCommandHandler : ICommand
    {
        public static readonly RibbonCommandHandler Instance = new RibbonCommandHandler();

#pragma warning disable CS0067 // Sự kiện bắt buộc của ICommand, không dùng
        public event EventHandler? CanExecuteChanged;
#pragma warning restore CS0067

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter)
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            if (parameter is RibbonCommandItem item && item.CommandParameter is string macro && macro.Length > 0)
            {
                // Hủy lệnh đang chạy (2 lần ESC) rồi mới gọi lệnh mới
                doc.SendStringToExecute("\x03\x03" + macro, true, false, true);
            }
        }
    }
}
