using System.Collections.Generic;
using System.ComponentModel;

namespace YFaster.Core.SanNen
{
    /// <summary>Cách tính khối lượng trong một ô lưới.</summary>
    public enum GridVolumeMethod
    {
        /// <summary>
        /// Phương pháp ô vuông (giáo trình thi công đất): ô cùng dấu V = a²/4·Σh;
        /// ô chuyển tiếp V_đắp = a²/4·(Σh⁺)²/Σ|h|, V_đào = a²/4·(Σh⁻)²/Σ|h|.
        /// Ô bị ranh giới cắt: nhân theo tỉ lệ diện tích phần nằm trong ranh.
        /// </summary>
        OVuong = 0,
        /// <summary>
        /// Chia mỗi ô thành 2 tam giác theo đường chéo, nội suy tuyến tính chiều cao đào đắp, tính chính xác phần đào và đắp
        /// (kể cả ô bị ranh giới cắt). Gần với cách tính Volume Surface (TIN) của Civil 3D hơn.
        /// </summary>
        TamGiac = 1,
        /// <summary>
        /// Theo mẫu bảng thống kê san nền: lấy đa giác ô (đã cắt theo ranh), cao độ tại từng đỉnh, chia phần đắp/đào theo
        /// đường h = 0 (nội suy tuyến tính trên cạnh); mỗi phần V = S × chiều cao trung bình các đỉnh của phần đó.
        /// </summary>
        DaGiac = 2,
    }

    /// <summary>Nguồn cao độ thiết kế.</summary>
    public enum DesignSource
    {
        /// <summary>Mặt thiết kế Civil 3D (DesignSurfaceName).</summary>
        MatThietKe = 0,
        /// <summary>Mặt phẳng: cao độ Z0 tại (X0, Y0) và độ dốc theo trục X, Y của bản vẽ.</summary>
        MatPhang = 1,
    }

    [Description("Mặt phẳng thiết kế: Z = Z0 + iX·(x − X0) + iY·(y − Y0), x/y là trục bản vẽ (x = Đông, y = Bắc).")]
    public sealed class DesignPlane
    {
        [Description("Cao độ tại điểm gốc (m).")] public double Z0 { get; set; }
        [Description("Tọa độ x bản vẽ (Đông) của điểm gốc.")] public double X0 { get; set; }
        [Description("Tọa độ y bản vẽ (Bắc) của điểm gốc.")] public double Y0 { get; set; }
        [Description("Độ dốc theo trục x bản vẽ (%), dương = cao dần về phía +x.")] public double SlopeXPercent { get; set; }
        [Description("Độ dốc theo trục y bản vẽ (%), dương = cao dần về phía +y.")] public double SlopeYPercent { get; set; }

        public double ElevationAt(double x, double y)
            => Z0 + (SlopeXPercent / 100.0 * (x - X0)) + (SlopeYPercent / 100.0 * (y - Y0));
    }

    [Description("Tham số YT_SN_KLNHANH: tính khối lượng san nền một ranh theo lưới ô vuông thẳng.")]
    public sealed class GridVolumeInput
    {
        [Description("Tên mặt tự nhiên (TinSurface).")] public string ExistingSurfaceName { get; set; } = "TN";
        [Description("Nguồn cao độ thiết kế.")] public DesignSource DesignSource { get; set; } = DesignSource.MatThietKe;
        [Description("Tên mặt thiết kế khi DesignSource = MatThietKe.")] public string? DesignSurfaceName { get; set; }
        [Description("Mặt phẳng thiết kế khi DesignSource = MatPhang.")] public DesignPlane? Plane { get; set; }
        [Description("Handle polyline khép kín làm ranh giới san nền.")] public string BoundaryHandle { get; set; } = string.Empty;
        [Description("Cạnh ô lưới (m). Thường 10, 20.")] public double CellSize { get; set; } = 20;
        [Description("Gốc lưới bắt về bội số của cạnh ô (đẹp số tọa độ). Mặc định true.")] public bool SnapOrigin { get; set; } = true;
        [Description("Cách tính. Mặc định TamGiac (chính xác với mặt h tuyến tính trong từng tam giác, gần Volume Surface của Civil 3D nhất).")]
        public GridVolumeMethod Method { get; set; } = GridVolumeMethod.TamGiac;
        [Description("Tự động ghép ô lẻ có diện tích nhỏ hơn tỉ lệ này (% diện tích ô đầy) vào ô kề (Ô GHÉP). Mặc định 33,33 (1/3 ô). 0 = không tự ghép.")]
        public double? MergeBelowPercent { get; set; } = 100.0 / 3;
        [Description("Ghép thủ công, mỗi mục \"ô_lẻ>ô_nhận\" theo tên ô, ví dụ \"H3:C12>H3:C11\". Hai ô phải kề cạnh; làm trước khi tự động ghép.")]
        public List<string> ManualMerges { get; set; } = new List<string>();
        [Description("Tên khu/lô (tên sheet và tiêu đề \"BẢNG THỐNG KÊ CHI TIẾT: <tên>\"). Bỏ trống = \"SAN_NEN\".")]
        public string? AreaName { get; set; }
        [Description("Vẽ lưới, cao độ nút, khối lượng ô vào bản vẽ. Mặc định true.")] public bool DrawGrid { get; set; } = true;
        [Description("Tiền tố layer cho đối tượng vẽ. Mặc định YT_SN.")] public string LayerPrefix { get; set; } = "YT_SN";
        [Description("Chiều cao chữ (đơn vị bản vẽ). Bỏ trống = cạnh ô / 12.")] public double? TextHeight { get; set; }
        [Description("Tệp .xlsx cần ghi bảng khối lượng. Bỏ trống = không ghi.")] public string? ExcelPath { get; set; }
    }

    [Description("Nút lưới.")]
    public sealed class GridNode
    {
        [Description("Chỉ số cột (theo x), từ 0.")] public int I { get; set; }
        [Description("Chỉ số hàng (theo y), từ 0.")] public int J { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        [Description("Cao độ tự nhiên. Null = ngoài mặt.")] public double? ExistingZ { get; set; }
        [Description("Cao độ thiết kế. Null = ngoài mặt.")] public double? DesignZ { get; set; }
        [Description("Chiều cao đào đắp = thiết kế − tự nhiên (dương = đắp, âm = đào).")] public double? Height { get; set; }
    }

    [Description("Đỉnh đa giác ô (đã cắt theo ranh), thứ tự theo chiều kim đồng hồ từ góc trên trái.")]
    public sealed class CellVertex
    {
        public double X { get; set; }
        public double Y { get; set; }
        [Description("Cao độ tự nhiên (CDTN). Null = ngoài mặt.")] public double? ExistingZ { get; set; }
        [Description("Cao độ thiết kế (CDTK). Null = ngoài mặt.")] public double? DesignZ { get; set; }
    }

    public enum CellStatus
    {
        /// <summary>Ô nằm trọn trong ranh.</summary>
        Day = 0,
        /// <summary>Ô bị ranh giới cắt.</summary>
        Le = 1,
        /// <summary>Thiếu cao độ tại góc ô (ngoài phạm vi mặt): không tính.</summary>
        ThieuCaoDo = 2,
    }

    [Description("Ô lưới.")]
    public sealed class GridCell
    {
        [Description("Tên ô H<hàng>:C<cột>; hàng đếm từ trên xuống (H1 ở phía Bắc), cột từ trái sang.")] public string Name { get; set; } = string.Empty;
        public int I { get; set; }
        public int J { get; set; }
        public CellStatus Status { get; set; }
        [Description("Diện tích phần ô nằm trong ranh (m²).")] public double Area { get; set; }
        [Description("Chiều cao đào đắp 4 góc: dưới trái, dưới phải, trên phải, trên trái.")] public List<double?> CornerHeights { get; set; } = new List<double?>();
        [Description("Chiều cao đào đắp trung bình 4 góc (m).")] public double? MeanHeight { get; set; }
        [Description("Khối lượng đào (m³, số dương).")] public double Cut { get; set; }
        [Description("Khối lượng đắp (m³).")] public double Fill { get; set; }
        [Description("Độ dốc mặt thiết kế trong ô (%).")] public double? DesignSlopePercent { get; set; }
        [Description("Đỉnh đa giác ô với CDTN/CDTK.")] public List<CellVertex> Vertices { get; set; } = new List<CellVertex>();
        [Description("Ô ghép: đã nhận thêm ô lẻ nhỏ kề bên.")] public bool Merged { get; set; }
        [Description("Tên các ô lẻ đã ghép vào ô này.")] public List<string> MergedFrom { get; set; } = new List<string>();
        [Description("Diện tích phần đắp (m²), chia theo đường h = 0.")] public double FillArea { get; set; }
        [Description("Diện tích phần đào (m²).")] public double CutArea { get; set; }
        [Description("Chiều cao đắp trung bình (m) = V đắp / S đắp.")] public double? FillMeanHeight { get; set; }
        [Description("Chiều sâu đào trung bình (m, số dương) = V đào / S đào.")] public double? CutMeanHeight { get; set; }
        [Description("Số đỉnh phần đắp (0 = không có).")] public int FillVertexCount { get; set; }
        [Description("Số đỉnh phần đào (0 = không có).")] public int CutVertexCount { get; set; }
        [Description("Điểm đặt block ô (trong đa giác ô, tọa độ bản vẽ).")] public double LabelX { get; set; }
        public double LabelY { get; set; }
        [Description("Khối lượng ròng = đắp − đào (m³): dương = ô đắp, âm = ô đào.")] public double Net { get; set; }
    }

    [Description("Kết quả khối lượng lưới ô vuông của một ranh/lô (YT_SN_KLNHANH, từng lô của YT_SN_KHOILUONG).")]
    public sealed class GridVolumeResult
    {
        public double CellSize { get; set; }
        public double OriginX { get; set; }
        public double OriginY { get; set; }
        public int Columns { get; set; }
        public int Rows { get; set; }
        public GridVolumeMethod Method { get; set; }
        public List<GridNode> Nodes { get; set; } = new List<GridNode>();
        public List<GridCell> Cells { get; set; } = new List<GridCell>();
        [Description("Tên khu/lô dùng cho bảng.")] public string AreaName { get; set; } = "SAN_NEN";
        [Description("Góc xoay lưới (độ, ngược chiều kim đồng hồ từ trục x bản vẽ). 0 = lưới thẳng.")] public double GridAngleDeg { get; set; }
        [Description("Điểm gốc lưới xoay (tọa độ bản vẽ); OriginX/OriginY là gốc trong hệ lưới.")] public double BaseX { get; set; }
        public double BaseY { get; set; }
        [Description("Mặt thiết kế đã dùng cho lô.")] public string? DesignSurfaceName { get; set; }
        public double TotalFillArea { get; set; }
        public double TotalCutArea { get; set; }
        [Description("Diện tích ranh giới (m²).")] public double BoundaryArea { get; set; }
        [Description("Diện tích đã tính khối lượng (m²).")] public double ComputedArea { get; set; }
        public double TotalCut { get; set; }
        public double TotalFill { get; set; }
        [Description("Đắp − đào (m³): dương = thiếu đất, âm = thừa đất.")] public double Balance { get; set; }
        [Description("Độ dày bóc hữu cơ đã dùng (m).")] public double StripDepth { get; set; }
        [Description("Độ dày vét bùn đã dùng (m).")] public double MuckDepth { get; set; }
        [Description("Khối lượng bóc hữu cơ = diện tích đã tính × độ dày (m³).")] public double StripVolume { get; set; }
        [Description("Khối lượng vét bùn = diện tích đã tính × độ dày (m³).")] public double MuckVolume { get; set; }
        [Description("Đắp theo Volume Surface Civil 3D trong ranh (m³), khi có kiểm tra chéo.")] public double? CheckFill { get; set; }
        [Description("Đào theo Volume Surface Civil 3D trong ranh (m³), khi có kiểm tra chéo.")] public double? CheckCut { get; set; }
        public string ExcelPath { get; set; } = string.Empty;
        public List<string> Notes { get; set; } = new List<string>();
    }

    [Description("Tham số YT_SN_DOCDOC: kiểm tra độ dốc mặt thiết kế san nền theo ô lưới.")]
    public sealed class SlopeCheckInput
    {
        [Description("Nguồn cao độ thiết kế.")] public DesignSource DesignSource { get; set; } = DesignSource.MatThietKe;
        public string? DesignSurfaceName { get; set; }
        public DesignPlane? Plane { get; set; }
        [Description("Handle polyline khép kín làm ranh giới.")] public string BoundaryHandle { get; set; } = string.Empty;
        [Description("Cạnh ô lưới (m).")] public double CellSize { get; set; } = 10;
        public bool SnapOrigin { get; set; } = true;
        [Description("Độ dốc nhỏ nhất (%). Bỏ trống = lấy sn.doc_san_nen_toi_thieu trong standards.vi.json (hiện chưa có giá trị đã đối chiếu → không kiểm).")]
        public double? MinSlopePercent { get; set; }
        [Description("Độ dốc lớn nhất (%). Bỏ trống = không kiểm.")] public double? MaxSlopePercent { get; set; }
    }

    public enum SlopeIssueKind { NhoHonToiThieu = 0, LonHonToiDa = 1 }

    [Description("Ô vi phạm độ dốc.")]
    public sealed class SlopeIssue
    {
        public string CellName { get; set; } = string.Empty;
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public double SlopePercent { get; set; }
        [Description("Hướng dốc xuống, góc phương vị độ (0 = Bắc, 90 = Đông).")] public double DownhillAzimuth { get; set; }
        public SlopeIssueKind Kind { get; set; }
        public double Limit { get; set; }
    }

    [Description("Kết quả YT_SN_DOCDOC.")]
    public sealed class SlopeCheckResult
    {
        public int CellCount { get; set; }
        public double? MinSlopeUsed { get; set; }
        public double? MaxSlopeUsed { get; set; }
        public double MinSlopeFound { get; set; }
        public double MaxSlopeFound { get; set; }
        public double MeanSlope { get; set; }
        public List<SlopeIssue> Issues { get; set; } = new List<SlopeIssue>();
        public List<string> Notes { get; set; } = new List<string>();
    }
}
