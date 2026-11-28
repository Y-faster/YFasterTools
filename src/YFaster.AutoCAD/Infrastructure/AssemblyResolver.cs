using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace YFaster.AutoCAD.Infrastructure
{
    /// <summary>
    /// Đảm bảo các DLL YFaster.* nằm cạnh plugin luôn được tìm thấy.
    /// Cần thiết vì: (1) .NET Framework nạp plugin trong "LoadFrom context" nên pack URI WPF
    /// (pack://application:,,,/YFaster.UI;component/...) có thể không phân giải được tên assembly;
    /// (2) bảo hiểm cho .NET 8/10 nếu AutoCAD không dò thư mục plugin.
    /// </summary>
    internal static class AssemblyResolver
    {
        private static bool _registered;

        public static void Register()
        {
            if (_registered) return;
            _registered = true;
            AppDomain.CurrentDomain.AssemblyResolve += OnResolve;
        }

        private static Assembly? OnResolve(object? sender, ResolveEventArgs args)
        {
            var name = new AssemblyName(args.Name).Name;
            if (name == null || !name.StartsWith("YFaster.", StringComparison.OrdinalIgnoreCase)) return null;

            var loaded = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
            if (loaded != null) return loaded;

            var dir = Path.GetDirectoryName(typeof(AssemblyResolver).Assembly.Location) ?? string.Empty;
            var path = Path.Combine(dir, name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        }
    }
}
