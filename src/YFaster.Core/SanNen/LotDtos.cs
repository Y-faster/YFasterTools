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
        [Description("Ghép ô thủ công trong lô, dạng \"H3:C12>H3:C11\" (ô lẻ>ô nhận).")] public List<string> ManualMerges { get; set; } = new List<string>();
    }

    [Description("Thiết lập san nền của bản vẽ (lưu trong bản vẽ): lưới chung, mặt tự nhiên, mặt thiết kế chung và danh sách lô.")]
    public sealed class SanNenSite
    {
        [Description("Phiên bản cấu trúc dữ liệu lưu trong bản vẽ.")] public int SchemaVersion { get; set; } = 1;
        [Description("Tên mặt tự nhiên (TinSurface).")] public string ExistingSurfaceName { get; set; } = string.Empty;
        [Description("Tên mặt thiết kế chung, dùng cho lô không chọn mặt riêng.")] public string DesignSurfaceName { get; set; } = string.Empty;
        [Description("Cạnh ô lưới (m).")] public double CellSize { get; set; } = 20;
        [Description("Góc xoay lưới (độ, ngược chiều kim đồng hồ từ trục x bản vẽ).")] public double GridAngleDeg { get; set; }
        [Description("Gốc lưới X (tọa độ bản vẽ); một nút lưới nằm tại gốc.")] public double BaseX { get; set; }
        [Description("Gốc lưới Y (tọa độ bản vẽ).")] public double BaseY { get; set; }
        [Description("Cách tính khối lượng. Mặc định TamGiac.")] public GridVolumeMethod Method { get; set; } = GridVolumeMethod.TamGiac;
        [Description("Tự ghép ô lẻ nhỏ hơn tỉ lệ này (%) diện tích ô lưới. Bỏ trống = không ghép. Mặc định 33,33.")]
        public double? MergeBelowPercent { get; set; } = 100.0 / 3;
        [Description("Số chữ số thập phân khi ghi bảng, block và Excel. Mặc định 2.")] public int Decimals { get; set; } = 2;
        public List<SanNenLot> Lots { get; set; } = new List<SanNenLot>();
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
}
