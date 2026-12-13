using System;
using System.Collections.Generic;
using System.Linq;

namespace YFaster.Core
{
    /// <summary>Thông tin hiển thị của một panel chuyên ngành (tab, tên panel, màu nhận diện).</summary>
    public sealed class DisciplineInfo
    {
        public DisciplineInfo(Discipline discipline, RibbonTabKind tab, string title, string code, string colorHex)
        {
            Discipline = discipline;
            Tab = tab;
            Title = title;
            Code = code;
            ColorHex = colorHex;
        }

        public Discipline Discipline { get; }
        public RibbonTabKind Tab { get; }
        public string Title { get; }
        /// <summary>Mã đoạn trong tên lệnh (KS, SN, GT...). Rỗng với panel khối CAD.</summary>
        public string Code { get; }
        /// <summary>Màu nhận diện dạng #RRGGBB, dùng cho icon tự sinh.</summary>
        public string ColorHex { get; }

        /// <summary>Danh sách theo thứ tự hiển thị: các panel tab Civil 3D trước, rồi tab CAD.</summary>
        public static IReadOnlyList<DisciplineInfo> All { get; } = new[]
        {
            new DisciplineInfo(Discipline.KhaoSat,   RibbonTabKind.Civil3D, "Khảo sát",    "KS", "#6D8B3A"),
            new DisciplineInfo(Discipline.SanNen,    RibbonTabKind.Civil3D, "San nền",     "SN", "#A1662F"),
            new DisciplineInfo(Discipline.GiaoThong, RibbonTabKind.Civil3D, "Giao thông",  "GT", "#E08A1E"),
            new DisciplineInfo(Discipline.ThoatNuoc, RibbonTabKind.Civil3D, "Thoát nước",  "TN", "#00897B"),
            new DisciplineInfo(Discipline.CapNuoc,   RibbonTabKind.Civil3D, "Cấp nước",    "CN", "#1E88E5"),
            new DisciplineInfo(Discipline.CapDien,   RibbonTabKind.Civil3D, "Cấp điện",    "CD", "#F2B705"),
            new DisciplineInfo(Discipline.ThongKe,   RibbonTabKind.Cad,     "Thống kê",    "",   "#5B6B7F"),
            new DisciplineInfo(Discipline.InAn,      RibbonTabKind.Cad,     "In ấn",       "",   "#455A64"),
            new DisciplineInfo(Discipline.BangBieu,  RibbonTabKind.Cad,     "Bảng biểu",   "",   "#546E7A"),
            new DisciplineInfo(Discipline.HeThong,   RibbonTabKind.Cad,     "Hệ thống",    "",   "#7E57C2"),
        };

        private static readonly Dictionary<Discipline, DisciplineInfo> Map = All.ToDictionary(i => i.Discipline);

        public static DisciplineInfo Get(Discipline d) =>
            Map.TryGetValue(d, out var info) ? info : throw new ArgumentOutOfRangeException(nameof(d));

        /// <summary>Tiêu đề tab hiển thị trên Ribbon.</summary>
        public static string TabTitle(RibbonTabKind tab) => tab == RibbonTabKind.Civil3D ? "YT Civil 3D" : "YT CAD";

        /// <summary>Id tab trên Ribbon (dùng để tìm và xóa khi dựng lại).</summary>
        public static string TabId(RibbonTabKind tab) => tab == RibbonTabKind.Civil3D ? "YT_TAB_C3D" : "YT_TAB_CAD";
    }
}
