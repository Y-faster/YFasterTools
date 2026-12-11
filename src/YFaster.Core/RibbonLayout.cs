using System;
using System.Collections.Generic;
using System.Linq;

namespace YFaster.Core
{
    public sealed class RibbonPanelLayout
    {
        public RibbonPanelLayout(DisciplineInfo info, IReadOnlyList<CommandDescriptor> commands)
        {
            Info = info;
            Commands = commands;
        }

        public DisciplineInfo Info { get; }
        public IReadOnlyList<CommandDescriptor> Commands { get; }
    }

    public sealed class RibbonTabLayout
    {
        public RibbonTabLayout(RibbonTabKind tab, IReadOnlyList<RibbonPanelLayout> panels)
        {
            Tab = tab;
            Panels = panels;
        }

        public RibbonTabKind Tab { get; }
        public string Title => DisciplineInfo.TabTitle(Tab);
        public string Id => DisciplineInfo.TabId(Tab);
        public IReadOnlyList<RibbonPanelLayout> Panels { get; }
    }

    /// <summary>Sắp lệnh vào tab và panel. Tách khỏi AdWindows để kiểm thử được.</summary>
    public static class RibbonLayout
    {
        /// <summary>
        /// Quy tắc: tab Civil 3D đứng trước tab CAD; tab Civil 3D và mọi lệnh RequiresCivil3D chỉ hiện khi
        /// Civil 3D đã nạp; panel không có lệnh bị ẩn (không hiện nút "Đang phát triển"); tab không có panel bị ẩn;
        /// lệnh trùng tên chỉ lấy một; trong panel sắp theo Order rồi theo tên.
        /// </summary>
        public static IReadOnlyList<RibbonTabLayout> Build(IEnumerable<CommandDescriptor> commands, bool civil3DLoaded)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            var visible = commands
                .Where(c => civil3DLoaded || !c.Meta.RequiresCivil3D)
                .GroupBy(c => c.GlobalName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();

            var tabs = new List<RibbonTabLayout>();
            foreach (var tab in new[] { RibbonTabKind.Civil3D, RibbonTabKind.Cad })
            {
                if (tab == RibbonTabKind.Civil3D && !civil3DLoaded) continue;
                var panels = DisciplineInfo.All
                    .Where(i => i.Tab == tab)
                    .Select(info => new RibbonPanelLayout(info, visible
                        .Where(c => c.Meta.Discipline == info.Discipline)
                        .OrderBy(c => c.Meta.Order)
                        .ThenBy(c => c.GlobalName, StringComparer.OrdinalIgnoreCase)
                        .ToList()))
                    .Where(p => p.Commands.Count > 0)
                    .ToList();
                if (panels.Count > 0) tabs.Add(new RibbonTabLayout(tab, panels));
            }
            return tabs;
        }
    }
}
