using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace YFaster.Core.Cad
{
    [Description("Một cặp thẻ thuộc tính (TAG) và giá trị.")]
    public sealed class AttributeValue
    {
        public AttributeValue() { }
        public AttributeValue(string tag, string value) { Tag = tag; Value = value; }

        [Description("Thẻ thuộc tính (TAG), viết hoa như trong định nghĩa block.")]
        public string Tag { get; set; } = string.Empty;
        [Description("Giá trị hiện tại.")]
        public string Value { get; set; } = string.Empty;
    }

    [Description("Một block reference đọc từ bản vẽ.")]
    public sealed class BlockInstance
    {
        [Description("Handle block reference (hex).")]
        public string Handle { get; set; } = string.Empty;
        [Description("Tên hiệu lực của block (block động: tên gốc, không phải *U...).")]
        public string Name { get; set; } = string.Empty;
        public string Layer { get; set; } = string.Empty;
        [Description("Không gian chứa block: \"Model\" hoặc tên layout giấy.")]
        public string Space { get; set; } = "Model";
        public List<AttributeValue> Attributes { get; set; } = new List<AttributeValue>();

        /// <summary>Giá trị thẻ (không phân biệt hoa thường); null nếu block không có thẻ này.</summary>
        public string? GetAttribute(string tag)
        {
            foreach (var a in Attributes)
                if (string.Equals(a.Tag, tag, StringComparison.OrdinalIgnoreCase)) return a.Value;
            return null;
        }
    }

    [Description("Tham số đếm block (YT_DEMBLOCK).")]
    public sealed class BlockCountInput
    {
        [Description("Handle các đối tượng cần đếm (chỉ block reference được tính). Rỗng = toàn bộ Model Space (hoặc mọi layout nếu AllLayouts).")]
        public List<string> Handles { get; set; } = new List<string>();
        [Description("Khi Handles rỗng: true = Model Space và mọi layout giấy; false = chỉ Model Space.")]
        public bool AllLayouts { get; set; }
        [Description("Lọc tên block theo mẫu ký tự đại diện * và ?, nhiều mẫu ngăn bằng dấu phẩy (ví dụ \"DEN*,TRU_?\"). Rỗng = mọi block.")]
        public string NameFilter { get; set; } = string.Empty;
        [Description("Chỉ lấy block thuộc các layer này. Rỗng = mọi layer.")]
        public List<string> Layers { get; set; } = new List<string>();
        [Description("Nhóm thêm theo layer.")]
        public bool GroupByLayer { get; set; }
        [Description("Nhóm thêm theo giá trị của thẻ thuộc tính này (ví dụ \"LOAI\"). Rỗng = không nhóm theo thuộc tính.")]
        public string GroupByAttribute { get; set; } = string.Empty;
        [Description("Tính cả block XREF (bản vẽ tham chiếu ngoài). Mặc định false.")]
        public bool IncludeXrefs { get; set; }
        [Description("Trả kèm danh sách từng block (Instances). Mặc định false để kết quả gọn.")]
        public bool ReturnInstances { get; set; }
    }

    [Description("Một dòng thống kê block.")]
    public sealed class BlockCountGroup
    {
        public string Name { get; set; } = string.Empty;
        [Description("Layer (rỗng khi không nhóm theo layer).")]
        public string Layer { get; set; } = string.Empty;
        [Description("Giá trị thuộc tính dùng để nhóm (rỗng khi không nhóm theo thuộc tính; \"(không có)\" khi block thiếu thẻ).")]
        public string AttributeValue { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    [Description("Kết quả đếm block.")]
    public sealed class BlockCountResult
    {
        public List<BlockCountGroup> Groups { get; set; } = new List<BlockCountGroup>();
        [Description("Tổng số block được đếm.")]
        public int Total { get; set; }
        [Description("Số tên block khác nhau.")]
        public int DistinctNames { get; set; }
        [Description("Các thẻ thuộc tính gặp trong các block được đếm (để chọn nhóm theo thuộc tính).")]
        public List<string> AttributeTags { get; set; } = new List<string>();
        [Description("Danh sách từng block, chỉ có khi ReturnInstances = true.")]
        public List<BlockInstance> Instances { get; set; } = new List<BlockInstance>();
    }

    /// <summary>Tùy chọn nhóm (dùng chung cho dịch vụ và form, form đổi tùy chọn không cần đọc lại bản vẽ).</summary>
    public sealed class BlockCountOptions
    {
        public string NameFilter { get; set; } = string.Empty;
        public IList<string>? Layers { get; set; }
        public bool GroupByLayer { get; set; }
        public string GroupByAttribute { get; set; } = string.Empty;
    }

    /// <summary>Đếm và nhóm block. Không phụ thuộc AutoCAD.</summary>
    public static class BlockCounter
    {
        /// <summary>Nhãn khi block không có thẻ thuộc tính dùng để nhóm.</summary>
        public const string MissingAttribute = "(không có)";

        public static BlockCountResult Group(IEnumerable<BlockInstance> instances, BlockCountOptions options)
        {
            if (instances == null) throw new ArgumentNullException(nameof(instances));
            options ??= new BlockCountOptions();
            var match = WildcardMatcher.Create(options.NameFilter);
            var layerOk = ThongKe.LayerStatsBuilder.LayerFilter(options.Layers);
            string attr = (options.GroupByAttribute ?? string.Empty).Trim();

            var list = instances.Where(i => i != null && match(i.Name) && layerOk(i.Layer)).ToList();
            var cmp = StringComparer.OrdinalIgnoreCase;
            var groups = list
                .GroupBy(i => new GroupKey(
                    i.Name,
                    options.GroupByLayer ? i.Layer : string.Empty,
                    attr.Length == 0 ? string.Empty : (i.GetAttribute(attr) ?? MissingAttribute)))
                .Select(g => new BlockCountGroup
                {
                    Name = g.First().Name,
                    Layer = options.GroupByLayer ? g.First().Layer : string.Empty,
                    AttributeValue = g.Key.Attr,
                    Count = g.Count(),
                })
                .OrderBy(g => g.Name, cmp)
                .ThenBy(g => g.Layer, cmp)
                .ThenBy(g => g.AttributeValue, NaturalStringComparer.Instance)
                .ToList();

            return new BlockCountResult
            {
                Groups = groups,
                Total = list.Count,
                DistinctNames = list.Select(i => i.Name).Distinct(cmp).Count(),
                AttributeTags = AttributeTags(list),
            };
        }

        /// <summary>Thẻ thuộc tính gặp trong danh sách, giữ thứ tự xuất hiện đầu tiên, không trùng (không phân biệt hoa thường).</summary>
        public static List<string> AttributeTags(IEnumerable<BlockInstance> instances)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var tags = new List<string>();
            foreach (var i in instances)
                foreach (var a in i.Attributes)
                    if (!string.IsNullOrEmpty(a.Tag) && seen.Add(a.Tag)) tags.Add(a.Tag);
            return tags;
        }

        private struct GroupKey : IEquatable<GroupKey>
        {
            public GroupKey(string name, string layer, string attr)
            {
                Name = name ?? string.Empty;
                Layer = layer ?? string.Empty;
                Attr = attr ?? string.Empty;
            }

            public string Name { get; }
            public string Layer { get; }
            public string Attr { get; }

            public bool Equals(GroupKey o) =>
                StringComparer.OrdinalIgnoreCase.Equals(Name, o.Name)
                && StringComparer.OrdinalIgnoreCase.Equals(Layer, o.Layer)
                && StringComparer.Ordinal.Equals(Attr, o.Attr);

            public override bool Equals(object? obj) => obj is GroupKey k && Equals(k);

            public override int GetHashCode() =>
                (StringComparer.OrdinalIgnoreCase.GetHashCode(Name) * 397)
                ^ (StringComparer.OrdinalIgnoreCase.GetHashCode(Layer) * 31)
                ^ StringComparer.Ordinal.GetHashCode(Attr);
        }
    }
}
