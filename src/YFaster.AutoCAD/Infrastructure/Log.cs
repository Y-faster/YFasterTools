using System;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace YFaster.AutoCAD.Infrastructure
{
    /// <summary>Ghi thông báo ra dòng lệnh AutoCAD. Có thể mở rộng ghi file log sau.</summary>
    internal static class Log
    {
        public static void Info(string message) => Write("[YFaster] " + message);

        public static void Error(string message, Exception ex) =>
            Write("[YFaster] LỖI: " + message + ": " + ex.Message);

        private static void Write(string text)
        {
            try
            {
                var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
                ed?.WriteMessage("\n" + text);
            }
            catch
            {
                // Không để lỗi ghi log làm sập AutoCAD.
            }
        }
    }
}
