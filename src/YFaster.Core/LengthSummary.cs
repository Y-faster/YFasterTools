using System;
using System.Collections.Generic;
using System.Linq;

namespace YFaster.Core
{
    public sealed class LengthItem
    {
        public LengthItem(string layer, string entityType, double length)
        {
            Layer = layer ?? string.Empty;
            EntityType = entityType ?? string.Empty;
            Length = length;
        }

        public string Layer { get; }
        public string EntityType { get; }
        public double Length { get; }
    }

    public sealed class LengthGroup
    {
        public LengthGroup(string layer, int count, double totalLength)
        {
            Layer = layer;
            Count = count;
            TotalLength = totalLength;
        }

        public string Layer { get; }
        public int Count { get; }
        public double TotalLength { get; }
    }

    /// <summary>Thống kê chiều dài theo layer (ví dụ: tổng chiều dài ống theo từng layer D300, D400...).</summary>
    public static class LengthSummary
    {
        public static IReadOnlyList<LengthGroup> ByLayer(IEnumerable<LengthItem> items)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            return items
                .Where(i => !double.IsNaN(i.Length) && !double.IsInfinity(i.Length) && i.Length >= 0)
                .GroupBy(i => i.Layer, StringComparer.OrdinalIgnoreCase)
                .Select(g => new LengthGroup(g.First().Layer, g.Count(), g.Sum(x => x.Length)))
                .OrderBy(g => g.Layer, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static double Total(IEnumerable<LengthGroup> groups) => groups.Sum(g => g.TotalLength);
    }
}
