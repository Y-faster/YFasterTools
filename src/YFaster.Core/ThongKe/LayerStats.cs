using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace YFaster.Core.ThongKe
{
    [Description("Tham số thống kê theo layer (YT_TONGDAI, YT_DIENTICH).")]
    public sealed class LayerStatsInput
    {
        [Description("Handle các đối tượng cần thống kê. Rỗng = mọi đối tượng phù hợp trong Model Space.")]
        public List<string> Handles { get; set; } = new List<string>();
        [Description("Chỉ lấy đối tượng thuộc các layer này (không phân biệt hoa thường). Rỗng = mọi layer.")]
        public List<string> Layers { get; set; } = new List<string>();
    }

    [Description("Một nhóm thống kê theo layer.")]
    public sealed class LayerStat
    {
        public string Layer { get; set; } = string.Empty;
        [Description("Số đối tượng.")] public int Count { get; set; }
        [Description("Tổng (chiều dài hoặc diện tích, đơn vị bản vẽ).")] public double Total { get; set; }
    }

    [Description("Kết quả thống kê theo layer.")]
    public sealed class LayerStatsResult
    {
        public List<LayerStat> Groups { get; set; } = new List<LayerStat>();
        public int ObjectCount { get; set; }
        public double Total { get; set; }
        [Description("Số đối tượng bị bỏ qua (không hợp lệ, không khép kín, lỗi hình học).")] public int Skipped { get; set; }
    }

    /// <summary>Gom số đo (chiều dài/diện tích) theo layer.</summary>
    public static class LayerStatsBuilder
    {
        public static LayerStatsResult Build(IEnumerable<KeyValuePair<string, double>> items, int skipped)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            var valid = items.Where(i => !double.IsNaN(i.Value) && !double.IsInfinity(i.Value) && i.Value >= 0).ToList();
            var groups = valid
                .GroupBy(i => i.Key ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .Select(g => new LayerStat { Layer = g.First().Key ?? string.Empty, Count = g.Count(), Total = g.Sum(x => x.Value) })
                .OrderBy(g => g.Layer, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return new LayerStatsResult
            {
                Groups = groups,
                ObjectCount = valid.Count,
                Total = groups.Sum(g => g.Total),
                Skipped = skipped + (items.Count() - valid.Count),
            };
        }

        /// <summary>Lọc theo danh sách layer (rỗng = nhận tất cả).</summary>
        public static Func<string, bool> LayerFilter(IEnumerable<string>? layers)
        {
            var set = new HashSet<string>((layers ?? Enumerable.Empty<string>()).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()),
                                          StringComparer.OrdinalIgnoreCase);
            return set.Count == 0 ? (Func<string, bool>)(_ => true) : l => set.Contains(l ?? string.Empty);
        }
    }
}
