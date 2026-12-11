namespace YFaster.Core
{
    /// <summary>Tab Ribbon mà một panel thuộc về.</summary>
    public enum RibbonTabKind
    {
        /// <summary>Tab "YT Civil 3D": chỉ hiện khi chạy trong Civil 3D (dựng mô hình hạ tầng).</summary>
        Civil3D = 0,
        /// <summary>Tab "YT CAD": hiện cả trong AutoCAD và Civil 3D (trình bày, in ấn).</summary>
        Cad = 1,
    }

    /// <summary>
    /// Panel chuyên ngành trên Ribbon. Mỗi giá trị thuộc đúng một tab (xem <see cref="DisciplineInfo.Tab"/>).
    /// Giá trị số cố định để không đổi ý nghĩa khi thêm panel mới.
    /// </summary>
    public enum Discipline
    {
        // Tab YT Civil 3D, xếp theo luồng dữ liệu dự án
        KhaoSat = 10,
        SanNen = 11,
        GiaoThong = 12,
        ThoatNuoc = 13,
        CapNuoc = 14,
        CapDien = 15,

        // Tab YT CAD, xếp theo tần suất dùng
        ThongKe = 20,
        InAn = 21,
        BangBieu = 22,
        HeThong = 23,
    }
}
