using System;
using System.IO;
using Autodesk.AutoCAD.Runtime;

namespace YFaster.AutoCAD.Infrastructure
{
    /// <summary>
    /// Chỉ nạp YFaster.Civil3D.dll khi đang chạy trong Civil 3D (AeccDbMgd đã có trong tiến trình).
    /// Nhờ vậy cùng một bundle chạy được cả AutoCAD thuần lẫn Civil 3D mà không báo lỗi thiếu DLL.
    /// </summary>
    internal static class Civil3DLoader
    {
        public const string AssemblyFile = "YFaster.Civil3D.dll";

        public static bool IsLoaded { get; private set; }

        public static bool TryLoad()
        {
            if (IsLoaded) return true;
            if (!HostInfo.IsCivil3D) return false;

            var dir = Path.GetDirectoryName(typeof(Civil3DLoader).Assembly.Location) ?? string.Empty;
            var path = Path.Combine(dir, AssemblyFile);
            if (!File.Exists(path))
            {
                Log.Info("Đang chạy Civil 3D nhưng không thấy " + AssemblyFile + " (bỏ qua nhóm lệnh Civil 3D).");
                return false;
            }

            try
            {
                // ExtensionLoader (khác Assembly.LoadFrom) đăng ký luôn các [CommandMethod] trong DLL.
                ExtensionLoader.Load(path);
                IsLoaded = true;
                Log.Info("Đã nạp nhóm lệnh Civil 3D.");
            }
            catch (System.Exception ex)
            {
                Log.Error("Không nạp được " + AssemblyFile, ex);
            }
            return IsLoaded;
        }
    }
}
