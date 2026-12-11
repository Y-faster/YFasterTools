using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace YFaster.Core.GiaoThong
{
    [Description("Tham số lệnh YT_C3D_TUYEN: liệt kê các tuyến (Alignment) trong bản vẽ.")]
    public sealed class AlignmentListInput
    {
        [Description("Chỉ lấy tuyến có tên chứa chuỗi này (không phân biệt hoa thường). Bỏ trống = tất cả.")]
        public string? NameContains { get; set; }
    }

    [Description("Một tuyến.")]
    public sealed class AlignmentInfo
    {
        public string Name { get; set; } = string.Empty;
        [Description("Lý trình đầu (m).")] public double StartStation { get; set; }
        [Description("Lý trình cuối (m).")] public double EndStation { get; set; }
        [Description("Chiều dài (m).")] public double Length { get; set; }
        [Description("Loại Alignment của Civil 3D: Centerline, Offset, CurbReturn, Utility (giao diện Civil 3D gọi là Miscellaneous), Rail.")] public string Type { get; set; } = string.Empty;
        [Description("Lý trình đầu dạng Km0+000.00.")] public string StartStationText { get; set; } = string.Empty;
        [Description("Lý trình cuối dạng Km0+000.00.")] public string EndStationText { get; set; } = string.Empty;
    }

    [Description("Kết quả lệnh YT_C3D_TUYEN.")]
    public sealed class AlignmentListResult
    {
        public List<AlignmentInfo> Items { get; set; } = new List<AlignmentInfo>();
        [Description("Số tuyến sau khi lọc.")] public int Count { get; set; }
        [Description("Tổng chiều dài các tuyến sau khi lọc (m).")] public double TotalLength { get; set; }
    }

    /// <summary>Phần logic thuần của YT_C3D_TUYEN (test được không cần Civil 3D). HỢP ĐỒNG.</summary>
    public static class AlignmentListBuilder
    {
        /// <summary>
        /// Lọc theo NameContains (bỏ qua nếu null/khoảng trắng; so khớp không phân biệt hoa thường),
        /// điền StartStationText/EndStationText bằng StationFormatter.Format (mặc định),
        /// sắp theo Name (StringComparer.CurrentCultureIgnoreCase), Count, TotalLength = tổng Length.
        /// Không sửa đối tượng đầu vào (tạo bản sao). raw null -> ArgumentNullException.
        /// </summary>
        public static AlignmentListResult Build(IEnumerable<AlignmentInfo> raw, AlignmentListInput? input)
        {
            if (raw == null) throw new ArgumentNullException(nameof(raw));
            string? filter = input?.NameContains;
            bool useFilter = !string.IsNullOrWhiteSpace(filter);

            var items = new List<AlignmentInfo>();
            foreach (var a in raw)
            {
                if (a == null) continue;
                string name = a.Name ?? string.Empty;
                if (useFilter && name.IndexOf(filter!, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                // Bản sao: không sửa đối tượng đầu vào
                items.Add(new AlignmentInfo
                {
                    Name = name,
                    StartStation = a.StartStation,
                    EndStation = a.EndStation,
                    Length = a.Length,
                    Type = a.Type ?? string.Empty,
                    StartStationText = StationFormatter.Format(a.StartStation),
                    EndStationText = StationFormatter.Format(a.EndStation),
                });
            }

            // OrderBy ổn định: tuyến cùng tên giữ thứ tự đầu vào
            var sorted = items.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            return new AlignmentListResult
            {
                Items = sorted,
                Count = sorted.Count,
                TotalLength = sorted.Sum(i => i.Length),
            };
        }
    }
}
