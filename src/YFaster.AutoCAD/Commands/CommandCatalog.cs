using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.Core;
using YFaster.Core.Catalog;

namespace YFaster.AutoCAD.Commands
{
    /// <summary>
    /// Cơ chế đăng ký lệnh: quét các assembly YFaster.* đã nạp, lấy mọi phương thức có đồng thời
    /// [CommandMethod] và [RibbonCommand]. Thêm lệnh mới = viết 1 phương thức + 2 attribute, không sửa Ribbon.
    /// </summary>
    internal static class CommandCatalog
    {
        public static IReadOnlyList<CommandDescriptor> Discover()
        {
            var result = new List<CommandDescriptor>();
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()
                         .Where(a => (a.GetName().Name ?? string.Empty).StartsWith("YFaster.", StringComparison.OrdinalIgnoreCase)))
            {
                foreach (var type in SafeTypes(asm))
                {
                    foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                    {
                        var cmd = m.GetCustomAttribute<CommandMethodAttribute>();
                        var meta = m.GetCustomAttribute<RibbonCommandAttribute>();
                        if (cmd != null && meta != null)
                        {
                            result.Add(new CommandDescriptor(cmd.GlobalName, meta));
                            var issues = CommandNameRules.Check(cmd.GlobalName);
                            if (issues.Count > 0)
                                Log.Info("Cảnh báo tên lệnh " + cmd.GlobalName + ": " + string.Join(" ", issues));
                        }
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// Xuất danh mục lệnh (cùng nguồn với Ribbon) thành JSON cho AI agent / MCP bridge.
        /// Định dạng xem <see cref="CatalogExporter"/>.
        /// </summary>
        public static string ExportJson() => CatalogExporter.ToJson(Discover());

        private static IEnumerable<Type> SafeTypes(Assembly asm)
        {
            try { return asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t != null)!; }
        }
    }
}
