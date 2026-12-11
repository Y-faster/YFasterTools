using System;
using System.Collections.Generic;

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
        public static Json.JsonValue Build(IEnumerable<CommandDescriptor> commands) => throw new NotImplementedException();
        public static string ToJson(IEnumerable<CommandDescriptor> commands, bool indented = true) => throw new NotImplementedException();
    }
}
