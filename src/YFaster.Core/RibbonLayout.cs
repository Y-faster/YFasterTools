using System;
using System.Collections.Generic;
using System.Linq;

namespace YFaster.Core
{
    /// <summary>Nhóm lệnh theo panel chuyên ngành. Tách khỏi AdWindows để kiểm thử được.</summary>
    public static class RibbonLayout
    {
        public static IReadOnlyList<KeyValuePair<DisciplineInfo, IReadOnlyList<CommandDescriptor>>> Group(
            IEnumerable<CommandDescriptor> commands, bool civil3DLoaded)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            var visible = commands
                .Where(c => civil3DLoaded || !c.Meta.RequiresCivil3D)
                .GroupBy(c => c.GlobalName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();

            return DisciplineInfo.All
                .Select(info => new KeyValuePair<DisciplineInfo, IReadOnlyList<CommandDescriptor>>(
                    info,
                    visible.Where(c => c.Meta.Discipline == info.Discipline)
                           .OrderBy(c => c.Meta.Order)
                           .ThenBy(c => c.GlobalName, StringComparer.OrdinalIgnoreCase)
                           .ToList()))
                .ToList();
        }
    }
}
