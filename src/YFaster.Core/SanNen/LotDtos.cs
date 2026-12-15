using System.Collections.Generic;
using System.ComponentModel;

namespace YFaster.Core.SanNen
{
    [Description("Một lô san nền: ranh khép kín và mặt thiết kế riêng (bỏ trống = mặt thiết kế chung của khu).")]
    public sealed class SanNenLot
    {
        [Description("Tên lô, duy nhất trong khu (ví dụ A2_2). Dùng làm tên sheet Excel và nhãn.")] public string Name { get; set; } = string.Empty;
        [Description("Handle polyline khép kín làm ranh lô.")] public string BoundaryHandle { get; set; } = string.Empty;
        [Description("Mặt thiết kế riêng của lô. Bỏ trống = dùng mặt thiết kế chung.")] public string? DesignSurfaceName { get; set; }
        [Description("Cốt san phẳng của lô (m). Có giá trị thì dùng thay cho mặt thiết kế.")] public double? DesignElevation { get; set; }
        [Description("Ghép ô thủ công trong lô, dạng \"H3:C12>H3:C11\" (ô lẻ>ô nhận).")] public List<string> ManualMerges { get; set; } = new List<string>();
        [Description("Kết quả lần tính gần nhất (null = chưa tính).")] public LotSummary? LastResult { get; set; }
    }

    [Description("Tóm tắt kết quả một lô, lưu cùng lô để bảng điều khiển hiện trạng thái.")]
    public sealed class LotSummary
    {
        [Description("Thời điểm tính (UTC, ISO 8601).")] public string ComputedUtc { get; set; } = string.Empty;
        [Description("Số ô đã tính.")] public int CellCount { get; set; }
        [Description("Diện tích đắp (m²).")] public double FillArea { get; set; }
        [Description("Khối lượng đắp (m³).")] public double Fill { get; set; }
        [Description("Diện tích đào (m²).")] public double CutArea { get; set; }
        [Description("Khối lượng đào (m³).")] public double Cut { get; set; }
    }

    [Description("Thiết lập san nền của bản vẽ (lưu trong bản vẽ): lưới chung, mặt tự nhiên, mặt thiết kế chung và danh sách lô.")]
    public sealed class SanNenSite
    {
        [Description("Phiên bản cấu trúc dữ liệu lưu trong bản vẽ.")] public int SchemaVersion { get; set; } = 1;
        [Description("Tên mặt tự nhiên (TinSurface).")] public string ExistingSurfaceName { get; set; } = string.Empty;
        [Description("Tên mặt thiết kế chung, dùng cho lô không chọn mặt riêng.")] public string DesignSurfaceName { get; set; } = string.Empty;
        [Description("Cạnh ô lưới (m).")] public double CellSize { get; set; } = 20;
        [Description("Góc xoay lưới (độ, ngược chiều kim đồng hồ từ trục x bản vẽ).")] public double GridAngleDeg { get; set; }
        [Description("Cách chọn góc lưới lần thiết lập gần nhất (TuDong / NhapTay), để giao diện mở lại đúng lựa chọn.")] public GridAngleMode AngleMode { get; set; } = GridAngleMode.TuDong;
        [Description("Gốc lưới X (tọa độ bản vẽ); một nút lưới nằm tại gốc.")] public double BaseX { get; set; }
        [Description("Gốc lưới Y (tọa độ bản vẽ).")] public double BaseY { get; set; }
        [Description("Cách tính khối lượng. Mặc định TamGiac.")] public GridVolumeMethod Method { get; set; } = GridVolumeMethod.TamGiac;
        [Description("Tự ghép ô lẻ nhỏ hơn tỉ lệ này (%) diện tích ô lưới. 0 = không ghép. Mặc định 33,33.")]
        public double? MergeBelowPercent { get; set; } = 100.0 / 3;
        [Description("Số chữ số thập phân của diện tích, khối lượng (bảng, block, Excel). Mặc định 2.")] public int Decimals { get; set; } = 2;
        [Description("Số chữ số thập phân của cao độ trên block nút. Mặc định 2.")] public int ElevationDecimals { get; set; } = 2;
        [Description("Tỉ lệ block ô và block nút. Bỏ trống = 0,085 × cạnh ô (ô 10 m → 0,85 như mẫu).")] public double? BlockScale { get; set; }
        [Description("Danh sách lô.")] public List<SanNenLot> Lots { get; set; } = new List<SanNenLot>();

        /// <summary>Tỉ lệ block thực dùng.</summary>
        public double EffectiveBlockScale() => BlockScale.HasValue && BlockScale.Value > 0 ? BlockScale.Value : 0.085 * CellSize;

        /// <summary>Tìm lô theo tên (không phân biệt hoa thường).</summary>
        public SanNenLot? FindLot(string? name)
            => string.IsNullOrWhiteSpace(name) ? null
               : Lots.Find(l => string.Equals(l.Name.Trim(), name!.Trim(), System.StringComparison.OrdinalIgnoreCase));
    }

    [Description("Kết quả tính khối lượng nhiều lô trên một lưới chung.")]
    public sealed class MultiLotResult
    {
        public double CellSize { get; set; }
        public double GridAngleDeg { get; set; }
        public double BaseX { get; set; }
        public double BaseY { get; set; }
        [Description("Số cột/hàng của lưới chung (tên ô H<hàng>:C<cột> thống nhất toàn khu).")] public int Columns { get; set; }
        public int Rows { get; set; }
        public GridVolumeMethod Method { get; set; }
        public int Decimals { get; set; } = 2;
        [Description("Kết quả từng lô (tọa độ bản vẽ).")] public List<GridVolumeResult> Lots { get; set; } = new List<GridVolumeResult>();
        public double TotalFillArea { get; set; }
        public double TotalFill { get; set; }
        public double TotalCutArea { get; set; }
        public double TotalCut { get; set; }
        [Description("Đắp − đào (m³): dương = thiếu đất, âm = thừa đất.")] public double Balance { get; set; }
        public string ExcelPath { get; set; } = string.Empty;
        public List<string> Notes { get; set; } = new List<string>();
    }

    /// <summary>Thao tác trên danh sách lô.</summary>
    public enum LotAction
    {
        /// <summary>Thêm lô mới (tên chưa có).</summary>
        Them = 0,
        /// <summary>Sửa lô có cùng tên (ranh, mặt thiết kế, cốt san, ghép ô).</summary>
        Sua = 1,
        /// <summary>Xóa lô và mọi đối tượng tool đã vẽ cho lô.</summary>
        Xoa = 2,
    }

    [Description("Tham số YT_SN_LO: thêm, sửa, xóa lô san nền lưu trong bản vẽ.")]
    public sealed class LotEditInput
    {
        [Description("Thao tác: Them, Sua, Xoa.")] public LotAction Action { get; set; } = LotAction.Them;
        [Description("Lô cần thêm/sửa (Xoa chỉ cần Name).")] public SanNenLot Lot { get; set; } = new SanNenLot();
    }

    /// <summary>Cách chọn góc xoay lưới.</summary>
    public enum GridAngleMode
    {
        /// <summary>Theo hình chữ nhật bao nhỏ nhất của các lô.</summary>
        TuDong = 0,
        /// <summary>Dùng GridAngleDeg nhập vào.</summary>
        NhapTay = 1,
    }

    [Description("Tham số YT_SN_LUOI: lưới chung của khu (mặt, cạnh ô, góc xoay, gốc), vẽ lưới cắt theo ranh lô.")]
    public sealed class GridSetupInput
    {
        [Description("Mặt tự nhiên. Bỏ trống = giữ giá trị đã lưu.")] public string? ExistingSurfaceName { get; set; }
        [Description("Mặt thiết kế chung. Bỏ trống = giữ giá trị đã lưu.")] public string? DesignSurfaceName { get; set; }
        [Description("Cạnh ô (m). Bỏ trống = giữ giá trị đã lưu.")] public double? CellSize { get; set; }
        [Description("TuDong = theo hình chữ nhật bao nhỏ nhất của các lô; NhapTay = dùng GridAngleDeg.")] public GridAngleMode AngleMode { get; set; } = GridAngleMode.TuDong;
        [Description("Góc xoay lưới (độ, ngược chiều kim đồng hồ từ trục x) khi AngleMode = NhapTay.")] public double GridAngleDeg { get; set; }
        [Description("Gốc lưới X. Bỏ trống cả X, Y = góc dưới trái hình bao các lô theo hướng lưới.")] public double? BaseX { get; set; }
        [Description("Gốc lưới Y.")] public double? BaseY { get; set; }
        [Description("Tự ghép ô lẻ nhỏ hơn tỉ lệ này (%). Bỏ trống = giữ giá trị đã lưu.")] public double? MergeBelowPercent { get; set; }
        [Description("Vẽ lưới cắt theo ranh từng lô (xóa lưới cũ của tool). Mặc định true.")] public bool DrawGrid { get; set; } = true;
    }

    [Description("Kết quả YT_SN_LUOI.")]
    public sealed class GridSetupResult
    {
        [Description("Thiết lập đã lưu.")] public SanNenSite Site { get; set; } = new SanNenSite();
        [Description("Số đoạn lưới đã vẽ.")] public int SegmentCount { get; set; }
        [Description("Số ô (ước tính) trong các lô.")] public int CellEstimate { get; set; }
        [Description("Ghi chú.")] public List<string> Notes { get; set; } = new List<string>();
    }

    [Description("Tham số YT_SN_KHOILUONG: tính khối lượng các lô đã lưu, vẽ block ô/nút, xuất Excel và bảng CAD.")]
    public sealed class MultiLotInput
    {
        [Description("Tên các lô cần tính. Rỗng = mọi lô.")] public List<string> LotNames { get; set; } = new List<string>();
        [Description("Cách tính. Bỏ trống = theo thiết lập đã lưu (mặc định TamGiac).")] public GridVolumeMethod? Method { get; set; }
        [Description("Số chữ số thập phân diện tích/khối lượng. Bỏ trống = theo thiết lập.")] public int? Decimals { get; set; }
        [Description("Xóa đối tượng tool đã vẽ cho các lô này trước khi vẽ lại. Mặc định true.")] public bool DeleteOld { get; set; } = true;
        [Description("Vẽ lưới cắt theo ranh lô.")] public bool DrawGrid { get; set; } = true;
        [Description("Vẽ block ô YT_SN_O (tên ô, diện tích, khối lượng ròng, chiều cao TB).")] public bool DrawCellBlocks { get; set; } = true;
        [Description("Vẽ block nút YT_SN_NUT (CĐTN, CĐTK, chênh cao) tại nút lưới trong lô.")] public bool DrawNodeBlocks { get; set; } = true;
        [Description("Vẽ viền ô ghép (màu vàng).")] public bool DrawMerged { get; set; } = true;
        [Description("Tệp .xlsx cần ghi (mỗi lô 1 sheet + 2 sheet tổng hợp). Bỏ trống = không ghi.")] public string? ExcelPath { get; set; }
        [Description("Chèn 2 bảng CAD (tổng hợp theo lô, theo cột lưới) tại TableX, TableY.")] public bool InsertTables { get; set; }
        [Description("Điểm chèn bảng X (góc trên trái).")] public double TableX { get; set; }
        [Description("Điểm chèn bảng Y.")] public double TableY { get; set; }
        [Description("Chiều cao chữ trong bảng CAD. Bỏ trống = 0,125 × cạnh ô.")] public double? TableTextHeight { get; set; }
    }

    [Description("Tham số YT_SN_TINHLAI: tính lại các lô bằng thiết lập đã lưu (khi mặt TN/TK thay đổi).")]
    public sealed class RecomputeInput
    {
        [Description("Tên lô cần tính lại. Rỗng = mọi lô đã tính ít nhất một lần.")]
        public List<string> LotNames { get; set; } = new List<string>();
    }

}
