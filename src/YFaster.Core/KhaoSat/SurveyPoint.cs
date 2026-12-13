using System.Collections.Generic;
using System.ComponentModel;

namespace YFaster.Core.KhaoSat
{
    /// <summary>
    /// Một điểm đo. Quy ước trắc địa VN: X = Bắc (Northing), Y = Đông (Easting).
    /// Trong bản vẽ AutoCAD/Civil 3D thì ngược lại: trục X bản vẽ = Đông, trục Y bản vẽ = Bắc.
    /// Để tránh nhầm, DTO dùng tên Northing/Easting.
    /// </summary>
    [Description("Một điểm đo: tên, tọa độ Bắc (X trắc địa VN), Đông (Y trắc địa VN), cao độ, mô tả.")]
    public sealed class SurveyPoint
    {
        [Description("Tên/số hiệu điểm.")] public string Name { get; set; } = string.Empty;
        [Description("Tọa độ Bắc (m) = X theo quy ước trắc địa VN = trục Y của bản vẽ.")] public double Northing { get; set; }
        [Description("Tọa độ Đông (m) = Y theo quy ước trắc địa VN = trục X của bản vẽ.")] public double Easting { get; set; }
        [Description("Cao độ (m).")] public double Elevation { get; set; }
        [Description("Mô tả/mã điểm (ví dụ TN, MD, TIM, COT).")] public string Description { get; set; } = string.Empty;
        [Description("Số dòng trong tệp nguồn (0 nếu không đọc từ tệp).")] public int Line { get; set; }

        public SurveyPoint Clone() => (SurveyPoint)MemberwiseClone();
    }

    /// <summary>Thứ tự cột trong tệp điểm. P = tên điểm, N = Bắc (X VN), E = Đông (Y VN), Z = cao độ, D = mô tả.</summary>
    public enum PointColumnOrder
    {
        /// <summary>Tự nhận dạng (có/không tên điểm, Bắc trước hay Đông trước theo độ lớn tọa độ VN2000).</summary>
        TuDong = 0,
        PNEZD = 1,
        PENZD = 2,
        NEZD = 3,
        ENZD = 4,
    }

    /// <summary>Dấu phân cách cột.</summary>
    public enum PointDelimiter
    {
        TuDong = 0,
        Phay = 1,
        ChamPhay = 2,
        Tab = 3,
        KhoangTrang = 4,
    }

    [Description("Một dòng không đọc được trong tệp điểm.")]
    public sealed class PointParseError
    {
        [Description("Số dòng (từ 1).")] public int Line { get; set; }
        [Description("Nội dung dòng (cắt bớt nếu dài).")] public string Text { get; set; } = string.Empty;
        [Description("Lý do.")] public string Reason { get; set; } = string.Empty;
    }

    [Description("Kết quả đọc tệp điểm.")]
    public sealed class PointParseResult
    {
        public List<SurveyPoint> Points { get; set; } = new List<SurveyPoint>();
        public List<PointParseError> Errors { get; set; } = new List<PointParseError>();
        [Description("Thứ tự cột đã dùng (sau khi tự nhận dạng).")] public PointColumnOrder Order { get; set; }
        [Description("Dấu phân cách đã dùng.")] public PointDelimiter Delimiter { get; set; }
        [Description("Số dòng tiêu đề/chú thích đã bỏ qua.")] public int SkippedLines { get; set; }
        [Description("Ghi chú về cách nhận dạng (ví dụ không chắc Bắc/Đông).")] public List<string> Notes { get; set; } = new List<string>();
    }
}
