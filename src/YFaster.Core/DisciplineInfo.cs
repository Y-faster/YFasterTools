using System;
using System.Collections.Generic;

namespace YFaster.Core
{
    /// <summary>Thông tin hiển thị của một chuyên ngành (tên panel, màu nhận diện).</summary>
    public sealed class DisciplineInfo
    {
        public DisciplineInfo(Discipline discipline, string title, string colorHex)
        {
            Discipline = discipline;
            Title = title;
            ColorHex = colorHex;
        }

        public Discipline Discipline { get; }
        public string Title { get; }
        /// <summary>Màu nhận diện dạng #RRGGBB, dùng cho icon tự sinh.</summary>
        public string ColorHex { get; }

        private static readonly Dictionary<Discipline, DisciplineInfo> Map = new Dictionary<Discipline, DisciplineInfo>
        {
            [Discipline.Chung] = new DisciplineInfo(Discipline.Chung, "Tiện ích chung", "#5B6B7F"),
            [Discipline.GiaoThong] = new DisciplineInfo(Discipline.GiaoThong, "Giao thông", "#E08A1E"),
            [Discipline.CapThoatNuoc] = new DisciplineInfo(Discipline.CapThoatNuoc, "Cấp thoát nước", "#1E88E5"),
            [Discipline.Dien] = new DisciplineInfo(Discipline.Dien, "Điện", "#F2B705"),
            [Discipline.PCCC] = new DisciplineInfo(Discipline.PCCC, "PCCC", "#D93025"),
            [Discipline.KienTruc] = new DisciplineInfo(Discipline.KienTruc, "Kiến trúc", "#7E57C2"),
        };

        public static DisciplineInfo Get(Discipline d) =>
            Map.TryGetValue(d, out var info) ? info : throw new ArgumentOutOfRangeException(nameof(d));

        /// <summary>Danh sách theo thứ tự hiển thị panel trên Ribbon.</summary>
        public static IReadOnlyList<DisciplineInfo> All { get; } = new[]
        {
            Map[Discipline.Chung], Map[Discipline.GiaoThong], Map[Discipline.CapThoatNuoc],
            Map[Discipline.Dien], Map[Discipline.PCCC], Map[Discipline.KienTruc],
        };
    }
}
