using System.Collections.Generic;
using System.ComponentModel;

namespace YFaster.Core.KhaoSat
{
    /// <summary>Nguồn điểm đo cho các lệnh khảo sát.</summary>
    public enum PointSource
    {
        /// <summary>Đọc từ tệp TXT/CSV (FilePath).</summary>
        Tep = 0,
        /// <summary>COGO point trong bản vẽ (lọc theo PointGroupName nếu có).</summary>
        BanVe = 1,
        /// <summary>Chữ cao độ (TEXT/MTEXT chứa một số) trong Model Space, lọc theo TextLayers.</summary>
        ChuCaoDo = 2,
    }

    [Description("Tham số chung chọn nguồn điểm: tệp hoặc COGO point trong bản vẽ.")]
    public sealed class PointSourceInput
    {
        [Description("Tep = đọc tệp TXT/CSV; BanVe = COGO point trong bản vẽ; ChuCaoDo = chữ ghi cao độ (TEXT/MTEXT) trong bản vẽ.")] public PointSource Source { get; set; } = PointSource.Tep;
        [Description("Đường dẫn tệp điểm (khi Source = Tep).")] public string? FilePath { get; set; }
        [Description("Thứ tự cột của tệp. TuDong = tự nhận dạng.")] public PointColumnOrder Order { get; set; } = PointColumnOrder.TuDong;
        [Description("Dấu phân cách cột của tệp. TuDong = tự nhận dạng.")] public PointDelimiter Delimiter { get; set; } = PointDelimiter.TuDong;
        [Description("Khi Source = BanVe: chỉ lấy điểm thuộc Point Group này. Bỏ trống = mọi COGO point.")] public string? PointGroupName { get; set; }
        [Description("Khi Source = ChuCaoDo: chỉ lấy chữ trên các layer này. Rỗng = mọi layer.")] public List<string> TextLayers { get; set; } = new List<string>();
    }

    // ---------- YT_KS_CHUDIEM ----------
    [Description("Tham số YT_KS_CHUDIEM: chuyển chữ cao độ (TEXT/MTEXT) trong bản vẽ thành COGO point.")]
    public sealed class TextToPointsInput
    {
        [Description("Chỉ lấy chữ trên các layer này. Rỗng = mọi layer.")] public List<string> Layers { get; set; } = new List<string>();
        [Description("Chỉ lấy chữ có handle trong danh sách (chọn trên màn hình). Rỗng = mọi chữ trong Model Space.")] public List<string> Handles { get; set; } = new List<string>();
        [Description("Tên Point Group cho các điểm tạo ra.")] public string PointGroupName { get; set; } = "CHU_CAO_DO";
        [Description("Tham số soát điểm chạy trước khi tạo.")] public PointCheckOptions Check { get; set; } = new PointCheckOptions();
    }

    // ---------- YT_KS_NHAPDIEM ----------
    [Description("Tham số YT_KS_NHAPDIEM: nhập điểm đo từ tệp TXT/CSV thành COGO point.")]
    public sealed class ImportPointsInput
    {
        [Description("Đường dẫn tệp điểm TXT/CSV.")] public string FilePath { get; set; } = string.Empty;
        [Description("Thứ tự cột. TuDong = tự nhận dạng (STT X Y Z Mô tả, X = Bắc).")] public PointColumnOrder Order { get; set; } = PointColumnOrder.TuDong;
        [Description("Dấu phân cách. TuDong = tự nhận dạng.")] public PointDelimiter Delimiter { get; set; } = PointDelimiter.TuDong;
        [Description("Tên Point Group tạo/ghi thêm cho các điểm vừa nhập. Bỏ trống = tên tệp.")] public string? PointGroupName { get; set; }
        [Description("Dừng (không nhập) nếu soát điểm thấy lỗi mức Lỗi (trùng tên, trùng vị trí khác cao độ, cao độ trống). Mặc định false: vẫn nhập và báo.")]
        public bool StopOnErrors { get; set; }
        [Description("Tham số soát điểm chạy trước khi nhập.")] public PointCheckOptions Check { get; set; } = new PointCheckOptions();
    }

    [Description("Kết quả YT_KS_NHAPDIEM.")]
    public sealed class ImportPointsResult
    {
        [Description("Số điểm đọc được từ tệp.")] public int ParsedCount { get; set; }
        [Description("Số COGO point đã tạo (0 khi dry-run hoặc dừng do lỗi).")] public int CreatedCount { get; set; }
        public string PointGroupName { get; set; } = string.Empty;
        [Description("Số hiệu COGO point đầu/cuối đã tạo.")] public long FirstPointNumber { get; set; }
        public long LastPointNumber { get; set; }
        public PointColumnOrder Order { get; set; }
        public PointDelimiter Delimiter { get; set; }
        public List<PointParseError> ParseErrors { get; set; } = new List<PointParseError>();
        public PointCheckResult Check { get; set; } = new PointCheckResult();
        public List<string> Notes { get; set; } = new List<string>();
    }

    // ---------- YT_KS_SOATDIEM ----------
    [Description("Tham số YT_KS_SOATDIEM: soát điểm đo (trùng, cao độ trống/ngoài khoảng/đột biến).")]
    public sealed class CheckPointsInput
    {
        public PointSourceInput Points { get; set; } = new PointSourceInput();
        public PointCheckOptions Options { get; set; } = new PointCheckOptions();
    }

    [Description("Kết quả YT_KS_SOATDIEM.")]
    public sealed class CheckPointsResult
    {
        public PointCheckResult Check { get; set; } = new PointCheckResult();
        public List<PointParseError> ParseErrors { get; set; } = new List<PointParseError>();
        public List<string> Notes { get; set; } = new List<string>();
    }

    // ---------- YT_KS_TAOMAT ----------
    [Description("Tham số YT_KS_TAOMAT: dựng mặt TIN (TinSurface) từ điểm đo.")]
    public sealed class BuildSurfaceInput
    {
        public PointSourceInput Points { get; set; } = new PointSourceInput();
        [Description("Tên mặt. Trùng tên mặt có sẵn thì báo lỗi (không ghi đè).")] public string SurfaceName { get; set; } = "TN";
        [Description("Tên Surface Style. Bỏ trống = style mặc định của bản vẽ.")] public string? StyleName { get; set; }
        [Description("Bỏ điểm có cao độ trống (0 hoặc <= -999) trước khi dựng. Mặc định true.")] public bool ExcludeEmptyElevation { get; set; } = true;
        [Description("Bỏ điểm trùng vị trí (giữ điểm đầu) trước khi dựng. Mặc định true.")] public bool ExcludeDuplicates { get; set; } = true;
        [Description("Dung sai trùng vị trí (m).")] public double DuplicateTolerance { get; set; } = 0.01;
        [Description("Cạnh tam giác dài nhất (m). Bỏ trống = không giới hạn (biên mặt có thể có tam giác dài bất thường).")]
        public double? MaxEdgeLength { get; set; }
    }

    [Description("Kết quả YT_KS_TAOMAT.")]
    public sealed class BuildSurfaceResult
    {
        public string SurfaceName { get; set; } = string.Empty;
        [Description("Handle của TinSurface vừa tạo (rỗng khi dry-run).")] public string Handle { get; set; } = string.Empty;
        public int InputPointCount { get; set; }
        [Description("Số điểm đưa vào mặt sau khi lọc.")] public int UsedPointCount { get; set; }
        public int ExcludedEmpty { get; set; }
        public int ExcludedDuplicates { get; set; }
        public double MinElevation { get; set; }
        public double MaxElevation { get; set; }
        public List<string> Notes { get; set; } = new List<string>();
    }

    // ---------- YT_KS_BANGTOADO ----------
    [Description("Tham số YT_KS_BANGTOADO: lập bảng tọa độ điểm, xuất Excel.")]
    public sealed class CoordinateTableInput
    {
        public PointSourceInput Points { get; set; } = new PointSourceInput();
        [Description("Số chữ số thập phân tọa độ. Mặc định 3.")] public int CoordinateDecimals { get; set; } = 3;
        [Description("Số chữ số thập phân cao độ. Mặc định 3.")] public int ElevationDecimals { get; set; } = 3;
        [Description("Sắp xếp theo tên điểm (so sánh số tự nhiên: 2 trước 10). Mặc định false = giữ thứ tự nguồn.")] public bool SortByName { get; set; }
        [Description("Tệp .xlsx cần ghi. Bỏ trống = không ghi tệp.")] public string? ExcelPath { get; set; }
        [Description("Tiêu đề bảng in trên sheet.")] public string Title { get; set; } = "BẢNG TỌA ĐỘ ĐIỂM";
    }

    [Description("Một dòng bảng tọa độ.")]
    public sealed class CoordinateRow
    {
        public int No { get; set; }
        public string Name { get; set; } = string.Empty;
        [Description("X (Bắc), m.")] public double X { get; set; }
        [Description("Y (Đông), m.")] public double Y { get; set; }
        [Description("Cao độ, m.")] public double Z { get; set; }
        public string Description { get; set; } = string.Empty;
    }

    [Description("Kết quả YT_KS_BANGTOADO.")]
    public sealed class CoordinateTableResult
    {
        public List<CoordinateRow> Rows { get; set; } = new List<CoordinateRow>();
        public int Count { get; set; }
        [Description("Tệp .xlsx đã ghi (rỗng nếu không ghi).")] public string ExcelPath { get; set; } = string.Empty;
        public List<PointParseError> ParseErrors { get; set; } = new List<PointParseError>();
        public List<string> Notes { get; set; } = new List<string>();
    }
}
