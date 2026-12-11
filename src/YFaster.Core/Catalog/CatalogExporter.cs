using System;
using System.Collections.Generic;
using System.Linq;
using YFaster.Core.Json;
using YFaster.Core.Services;

namespace YFaster.Core.Catalog
{
    /// <summary>
    /// Xuất danh mục lệnh (một nguồn với Ribbon) thành JSON để AI agent / MCP bridge đọc. HỢP ĐỒNG.
    /// Định dạng:
    /// { "schemaVersion": "1", "product": "YFaster Tools", "commands": [
    ///   { "name": "YT_C3D_TUYEN", "label": "Danh sách tuyến", "description": "...",
    ///     "tab": "Civil3D", "panel": "GiaoThong", "panelTitle": "Giao thông",
    ///     "access": "ReadOnly", "requiresCivil3D": true, "headless": true,
    ///     "inputSchema": {...}, "resultSchema": {...} } ] }
    /// - label: bỏ "\n" thay bằng dấu cách. headless = Meta.Service != null và là CommandService&lt;,&gt;.
    /// - inputSchema/resultSchema chỉ có khi headless.
    /// - Sắp theo tab (Civil3D trước), rồi thứ tự panel trong DisciplineInfo.All, rồi Order, rồi tên; trùng tên lấy một.
    /// </summary>
    public static class CatalogExporter
    {
        public static JsonValue Build(IEnumerable<CommandDescriptor> commands)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));

            var panelIndex = new Dictionary<Discipline, int>();
            for (int i = 0; i < DisciplineInfo.All.Count; i++) panelIndex[DisciplineInfo.All[i].Discipline] = i;

            // Trùng tên (không phân biệt hoa thường): lấy lệnh xuất hiện đầu tiên, giống RibbonLayout.Build
            var ordered = commands
                .Where(c => c != null && c.Meta != null)
                .GroupBy(c => c.GlobalName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(c => DisciplineInfo.Get(c.Meta.Discipline).Tab == RibbonTabKind.Civil3D ? 0 : 1)
                .ThenBy(c => panelIndex[c.Meta.Discipline])
                .ThenBy(c => c.Meta.Order)
                .ThenBy(c => c.GlobalName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var list = JsonValue.NewArray();
            foreach (var c in ordered) list.Add(BuildCommand(c));

            var root = JsonValue.NewObject();
            root["schemaVersion"] = JsonValue.From("1");
            root["product"] = JsonValue.From("YFaster Tools");
            root["commands"] = list;
            return root;
        }

        public static string ToJson(IEnumerable<CommandDescriptor> commands, bool indented = true) => Build(commands).ToJson(indented);

        private static JsonValue BuildCommand(CommandDescriptor c)
        {
            var meta = c.Meta;
            var info = DisciplineInfo.Get(meta.Discipline);

            Type input = typeof(object), result = typeof(object);
            bool headless = meta.Service != null && CommandService<object, object>.TryGetIoTypes(meta.Service, out input, out result);

            var o = JsonValue.NewObject();
            o["name"] = JsonValue.From(c.GlobalName);
            o["label"] = JsonValue.From(FlattenLabel(meta.Label));
            o["description"] = JsonValue.From(meta.EffectiveDescription);
            o["tab"] = JsonValue.From(info.Tab.ToString());
            o["panel"] = JsonValue.From(meta.Discipline.ToString());
            o["panelTitle"] = JsonValue.From(info.Title);
            o["access"] = JsonValue.From(meta.Access.ToString());
            o["requiresCivil3D"] = JsonValue.From(meta.RequiresCivil3D);
            o["headless"] = JsonValue.From(headless);
            if (headless)
            {
                o["inputSchema"] = JsonSchemaGenerator.Generate(input);
                o["resultSchema"] = JsonSchemaGenerator.Generate(result);
            }
            return o;
        }

        /// <summary>Nhãn nút lớn có "\n" để xuống dòng; trong danh mục ghép thành một dòng.</summary>
        private static string FlattenLabel(string? label) =>
            (label ?? string.Empty).Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ");
    }
}
